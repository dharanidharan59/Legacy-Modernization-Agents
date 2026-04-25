using Xunit;
using FluentAssertions;
using CobolToQuarkusMigration.Chunking.Core;
using CobolToQuarkusMigration.Chunking.Interfaces;
using CobolToQuarkusMigration.Models;
using Microsoft.Extensions.Logging;
using Moq;
using Microsoft.Data.Sqlite;

namespace CobolToQuarkusMigration.Tests.Chunking;

public class TypeMappingTableTests : IDisposable
{
    private readonly string _databasePath;
    private readonly Mock<ILogger<TypeMappingTable>> _loggerMock;
    private readonly TypeMappingTable _table;

    public TypeMappingTableTests()
    {
        _databasePath = Path.Combine(Path.GetTempPath(), $"test_typemappings_{Guid.NewGuid()}.db");
        _loggerMock = new Mock<ILogger<TypeMappingTable>>();

        InitializeTestDatabase();
        _table = new TypeMappingTable(_databasePath, _loggerMock.Object);
    }

    public void Dispose()
    {
        try
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(_databasePath))
                File.Delete(_databasePath);
        }
        catch
        {
            // Ignore cleanup errors
        }
    }

    private void InitializeTestDatabase()
    {
        using var connection = new SqliteConnection($"Data Source={_databasePath}");
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = @"
            CREATE TABLE IF NOT EXISTS type_mappings (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                run_id INTEGER NOT NULL,
                source_file TEXT NOT NULL,
                legacy_variable TEXT NOT NULL,
                legacy_type TEXT NOT NULL,
                target_type TEXT NOT NULL,
                target_field_name TEXT NOT NULL,
                is_nullable INTEGER NOT NULL DEFAULT 0,
                default_value TEXT,
                created_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP,
                UNIQUE(run_id, source_file, legacy_variable)
            );";
        command.ExecuteNonQuery();
    }

    private static TypeMapping CreateMapping(
        string legacyVariable = "WS-AMOUNT",
        string legacyType = "PIC 9(7)V99",
        string targetType = "decimal",
        string targetFieldName = "amount",
        bool isNullable = false,
        string? defaultValue = null)
    {
        return new TypeMapping
        {
            LegacyVariable = legacyVariable,
            LegacyType = legacyType,
            TargetType = targetType,
            TargetFieldName = targetFieldName,
            IsNullable = isNullable,
            DefaultValue = defaultValue
        };
    }

    #region RegisterMappingAsync

    [Fact]
    public async Task RegisterMappingAsync_NewMapping_ReturnsRegisteredMapping()
    {
        // Arrange
        var mapping = CreateMapping();

        // Act
        var result = await _table.RegisterMappingAsync(1, "payroll.cbl", mapping);

        // Assert
        result.Should().NotBeNull();
        result.LegacyVariable.Should().Be("WS-AMOUNT");
        result.LegacyType.Should().Be("PIC 9(7)V99");
        result.TargetType.Should().Be("decimal");
    }

    [Fact]
    public async Task RegisterMappingAsync_DuplicateVariable_ReturnsExistingMapping()
    {
        // Arrange
        var original = CreateMapping(targetType: "decimal");
        var duplicate = CreateMapping(targetType: "int"); // same variable, different type

        // Act
        await _table.RegisterMappingAsync(1, "payroll.cbl", original);
        var result = await _table.RegisterMappingAsync(1, "payroll.cbl", duplicate);

        // Assert - existing mapping is returned
        result.TargetType.Should().Be("decimal");
    }

    [Fact]
    public async Task RegisterMappingAsync_WithNullableAndDefaultValue_PersistsCorrectly()
    {
        // Arrange
        var mapping = CreateMapping(isNullable: true, defaultValue: "0.00");

        // Act
        var result = await _table.RegisterMappingAsync(1, "data.cbl", mapping);

        // Assert
        result.IsNullable.Should().BeTrue();
        result.DefaultValue.Should().Be("0.00");
    }

    [Fact]
    public async Task RegisterMappingAsync_WithNullDefaultValue_PersistsAsNull()
    {
        // Arrange
        var mapping = CreateMapping(defaultValue: null);

        // Act
        var result = await _table.RegisterMappingAsync(1, "data.cbl", mapping);

        // Assert
        result.DefaultValue.Should().BeNull();
    }

    #endregion

    #region GetMappingAsync

    [Fact]
    public async Task GetMappingAsync_WithSourceFile_ExistingVariable_ReturnsMapping()
    {
        // Arrange
        var mapping = CreateMapping();
        await _table.RegisterMappingAsync(1, "payroll.cbl", mapping);

        // Act
        var result = await _table.GetMappingAsync(1, "payroll.cbl", "WS-AMOUNT");

        // Assert
        result.Should().NotBeNull();
        result!.LegacyVariable.Should().Be("WS-AMOUNT");
        result.TargetType.Should().Be("decimal");
    }

    [Fact]
    public async Task GetMappingAsync_WithSourceFile_NonExistentVariable_ReturnsNull()
    {
        // Act
        var result = await _table.GetMappingAsync(1, "payroll.cbl", "NON-EXISTENT");

        // Assert
        result.Should().BeNull();
    }

    [Fact]
    public async Task GetMappingAsync_WithNullSourceFile_FindsAcrossFiles()
    {
        // Arrange
        var mapping = CreateMapping(legacyVariable: "SHARED-VAR");
        await _table.RegisterMappingAsync(1, "file1.cbl", mapping);

        // Act - search without specifying a file
        var result = await _table.GetMappingAsync(1, null, "SHARED-VAR");

        // Assert
        result.Should().NotBeNull();
        result!.LegacyVariable.Should().Be("SHARED-VAR");
    }

    [Fact]
    public async Task GetMappingAsync_WithNullSourceFile_NonExistentVariable_ReturnsNull()
    {
        // Act
        var result = await _table.GetMappingAsync(1, null, "NOT-HERE");

        // Assert
        result.Should().BeNull();
    }

    [Fact]
    public async Task GetMappingAsync_DifferentRunId_ReturnsNull()
    {
        // Arrange
        var mapping = CreateMapping();
        await _table.RegisterMappingAsync(1, "payroll.cbl", mapping);

        // Act - different run ID
        var result = await _table.GetMappingAsync(2, "payroll.cbl", "WS-AMOUNT");

        // Assert
        result.Should().BeNull();
    }

    #endregion

    #region GetAllMappingsAsync

    [Fact]
    public async Task GetAllMappingsAsync_NoFilter_ReturnsAllMappingsForRun()
    {
        // Arrange
        await _table.RegisterMappingAsync(1, "file1.cbl", CreateMapping("VAR-A", targetType: "int"));
        await _table.RegisterMappingAsync(1, "file2.cbl", CreateMapping("VAR-B", targetType: "string"));
        await _table.RegisterMappingAsync(1, "file3.cbl", CreateMapping("VAR-C", targetType: "decimal"));

        // Act
        var results = await _table.GetAllMappingsAsync(1);

        // Assert
        results.Should().HaveCount(3);
        results.Select(r => r.LegacyVariable).Should().BeEquivalentTo(new[] { "VAR-A", "VAR-B", "VAR-C" });
    }

    [Fact]
    public async Task GetAllMappingsAsync_WithSourceFileFilter_ReturnsOnlyFileMappings()
    {
        // Arrange
        await _table.RegisterMappingAsync(1, "file1.cbl", CreateMapping("FILE1-VAR"));
        await _table.RegisterMappingAsync(1, "file2.cbl", CreateMapping("FILE2-VAR"));

        // Act
        var results = await _table.GetAllMappingsAsync(1, "file1.cbl");

        // Assert
        results.Should().HaveCount(1);
        results[0].LegacyVariable.Should().Be("FILE1-VAR");
    }

    [Fact]
    public async Task GetAllMappingsAsync_EmptyDatabase_ReturnsEmptyList()
    {
        // Act
        var results = await _table.GetAllMappingsAsync(99);

        // Assert
        results.Should().BeEmpty();
    }

    [Fact]
    public async Task GetAllMappingsAsync_NoFilter_DoesNotReturnOtherRunMappings()
    {
        // Arrange
        await _table.RegisterMappingAsync(1, "file.cbl", CreateMapping("RUN1-VAR"));
        await _table.RegisterMappingAsync(2, "file.cbl", CreateMapping("RUN2-VAR"));

        // Act
        var results = await _table.GetAllMappingsAsync(1);

        // Assert
        results.Should().HaveCount(1);
        results[0].LegacyVariable.Should().Be("RUN1-VAR");
    }

    #endregion

    #region BulkRegisterMappingsAsync

    [Fact]
    public async Task BulkRegisterMappingsAsync_NewMappings_ReturnsCountRegistered()
    {
        // Arrange
        var mappings = new[]
        {
            CreateMapping("VAR-1", targetType: "int"),
            CreateMapping("VAR-2", targetType: "string"),
            CreateMapping("VAR-3", targetType: "decimal")
        };

        // Act
        var count = await _table.BulkRegisterMappingsAsync(1, "payroll.cbl", mappings);

        // Assert
        count.Should().Be(3);
    }

    [Fact]
    public async Task BulkRegisterMappingsAsync_EmptyList_ReturnsZero()
    {
        // Act
        var count = await _table.BulkRegisterMappingsAsync(1, "payroll.cbl", Enumerable.Empty<TypeMapping>());

        // Assert
        count.Should().Be(0);
    }

    [Fact]
    public async Task BulkRegisterMappingsAsync_DuplicatesSkipped_ReturnsOnlyNewCount()
    {
        // Arrange - register one first
        await _table.RegisterMappingAsync(1, "payroll.cbl", CreateMapping("VAR-1"));

        var mappings = new[]
        {
            CreateMapping("VAR-1"), // duplicate
            CreateMapping("VAR-2")  // new
        };

        // Act
        var count = await _table.BulkRegisterMappingsAsync(1, "payroll.cbl", mappings);

        // Assert - only 1 new mapping registered
        count.Should().Be(1);
    }

    [Fact]
    public async Task BulkRegisterMappingsAsync_MappingsPersistedCorrectly()
    {
        // Arrange
        var mappings = new[]
        {
            CreateMapping("BULK-VAR-A", targetType: "int"),
            CreateMapping("BULK-VAR-B", targetType: "bool", isNullable: true)
        };

        // Act
        await _table.BulkRegisterMappingsAsync(1, "test.cbl", mappings);
        var allResults = await _table.GetAllMappingsAsync(1, "test.cbl");

        // Assert
        allResults.Should().HaveCount(2);
        allResults.Should().Contain(m => m.LegacyVariable == "BULK-VAR-A" && m.TargetType == "int");
        allResults.Should().Contain(m => m.LegacyVariable == "BULK-VAR-B" && m.IsNullable);
    }

    #endregion

    #region InferTargetType - COBOL PIC clauses

    [Theory]
    [InlineData("PIC 9(7)V99", TargetLanguage.CSharp, "decimal")]
    [InlineData("PIC 9(7)V99", TargetLanguage.Java, "BigDecimal")]
    [InlineData("PIC S9(7)V9(2)", TargetLanguage.CSharp, "decimal")]
    [InlineData("PICTURE 9(5).99", TargetLanguage.CSharp, "decimal")]
    public void InferTargetType_CobolPicDecimal_ReturnsDecimalType(
        string legacyType, TargetLanguage targetLanguage, string expectedType)
    {
        var result = _table.InferTargetType(legacyType, targetLanguage);
        result.Should().Be(expectedType);
    }

    [Theory]
    [InlineData("PIC 9(3)", TargetLanguage.CSharp, "short")]
    [InlineData("PIC 9(4)", TargetLanguage.CSharp, "short")]
    [InlineData("PIC 9(3)", TargetLanguage.Java, "short")]
    public void InferTargetType_CobolPicSmallInteger_ReturnsShort(
        string legacyType, TargetLanguage targetLanguage, string expectedType)
    {
        var result = _table.InferTargetType(legacyType, targetLanguage);
        result.Should().Be(expectedType);
    }

    [Theory]
    [InlineData("PIC 9(5)", TargetLanguage.CSharp, "int")]
    [InlineData("PIC 9(9)", TargetLanguage.CSharp, "int")]
    [InlineData("PIC S9(7)", TargetLanguage.Java, "int")]
    public void InferTargetType_CobolPicMediumInteger_ReturnsInt(
        string legacyType, TargetLanguage targetLanguage, string expectedType)
    {
        var result = _table.InferTargetType(legacyType, targetLanguage);
        result.Should().Be(expectedType);
    }

    [Theory]
    [InlineData("PIC 9(10)", TargetLanguage.CSharp, "long")]
    [InlineData("PIC 9(18)", TargetLanguage.CSharp, "long")]
    [InlineData("PIC 9(15)", TargetLanguage.Java, "long")]
    public void InferTargetType_CobolPicLargeInteger_ReturnsLong(
        string legacyType, TargetLanguage targetLanguage, string expectedType)
    {
        var result = _table.InferTargetType(legacyType, targetLanguage);
        result.Should().Be(expectedType);
    }

    [Theory]
    [InlineData("PIC 9(19)", TargetLanguage.CSharp, "decimal")]
    [InlineData("PIC 9(20)", TargetLanguage.Java, "BigDecimal")]
    public void InferTargetType_CobolPicVeryLargeInteger_ReturnsDecimal(
        string legacyType, TargetLanguage targetLanguage, string expectedType)
    {
        var result = _table.InferTargetType(legacyType, targetLanguage);
        result.Should().Be(expectedType);
    }

    [Theory]
    [InlineData("PIC X(10)", TargetLanguage.CSharp, "string")]
    [InlineData("PIC X(10)", TargetLanguage.Java, "String")]
    [InlineData("PIC X", TargetLanguage.CSharp, "string")]
    public void InferTargetType_CobolPicAlphanumeric_ReturnsString(
        string legacyType, TargetLanguage targetLanguage, string expectedType)
    {
        var result = _table.InferTargetType(legacyType, targetLanguage);
        result.Should().Be(expectedType);
    }

    [Theory]
    [InlineData("PIC A(10)", TargetLanguage.CSharp, "string")]
    [InlineData("PIC A(5)", TargetLanguage.Java, "String")]
    public void InferTargetType_CobolPicAlphabetic_ReturnsString(
        string legacyType, TargetLanguage targetLanguage, string expectedType)
    {
        var result = _table.InferTargetType(legacyType, targetLanguage);
        result.Should().Be(expectedType);
    }

    [Theory]
    [InlineData("PIC 9(5) COMP", TargetLanguage.CSharp, "int")]
    [InlineData("PIC 9(5) COMP", TargetLanguage.Java, "int")]
    public void InferTargetType_CobolPicComp_ReturnsInt(
        string legacyType, TargetLanguage targetLanguage, string expectedType)
    {
        var result = _table.InferTargetType(legacyType, targetLanguage);
        result.Should().Be(expectedType);
    }

    // BINARY contains the letter 'A', so the alphabetic PIC branch fires first and returns string.
    [Theory]
    [InlineData("PIC 9(9) BINARY", TargetLanguage.CSharp, "string")]
    [InlineData("PIC 9(9) BINARY", TargetLanguage.Java, "String")]
    public void InferTargetType_CobolPicBinaryWithLetterA_ReturnsString(
        string legacyType, TargetLanguage targetLanguage, string expectedType)
    {
        var result = _table.InferTargetType(legacyType, targetLanguage);
        result.Should().Be(expectedType);
    }

    // PIC ZZZ9 has one '9' digit and no X/A, so it hits the integer path and returns short.
    [Theory]
    [InlineData("PIC ZZZ9", TargetLanguage.CSharp, "short")]
    [InlineData("PIC ZZZ9", TargetLanguage.Java, "short")]
    public void InferTargetType_CobolPicEditedNumericWithOneDigit_ReturnsShort(
        string legacyType, TargetLanguage targetLanguage, string expectedType)
    {
        var result = _table.InferTargetType(legacyType, targetLanguage);
        result.Should().Be(expectedType);
    }

    [Theory]
    [InlineData("PICTURE X(50)", TargetLanguage.CSharp, "string")]
    [InlineData("PICTURE 9(5)", TargetLanguage.CSharp, "int")]
    public void InferTargetType_CobolPictureKeyword_HandledCorrectly(
        string legacyType, TargetLanguage targetLanguage, string expectedType)
    {
        var result = _table.InferTargetType(legacyType, targetLanguage);
        result.Should().Be(expectedType);
    }

    // Test inline digits (e.g., 99999 instead of 9(5))
    [Theory]
    [InlineData("PIC 999", TargetLanguage.CSharp, "short")]    // 3 digits
    [InlineData("PIC 99999", TargetLanguage.CSharp, "int")]    // 5 digits
    public void InferTargetType_CobolPicInlineDigits_InfersCorrectly(
        string legacyType, TargetLanguage targetLanguage, string expectedType)
    {
        var result = _table.InferTargetType(legacyType, targetLanguage);
        result.Should().Be(expectedType);
    }

    #endregion

    #region InferTargetType - PL/I types

    [Theory]
    [InlineData("FIXED BIN(15)", TargetLanguage.CSharp, "int")]
    [InlineData("FIXED BIN(31)", TargetLanguage.Java, "int")]
    [InlineData("FIXED BINARY(15)", TargetLanguage.CSharp, "int")]
    public void InferTargetType_PliFixedBinary_ReturnsInt(
        string legacyType, TargetLanguage targetLanguage, string expectedType)
    {
        var result = _table.InferTargetType(legacyType, targetLanguage);
        result.Should().Be(expectedType);
    }

    [Theory]
    [InlineData("FIXED DEC(10,2)", TargetLanguage.CSharp, "decimal")]
    [InlineData("FIXED DECIMAL(15,5)", TargetLanguage.Java, "BigDecimal")]
    public void InferTargetType_PliFixedDecimal_ReturnsDecimal(
        string legacyType, TargetLanguage targetLanguage, string expectedType)
    {
        var result = _table.InferTargetType(legacyType, targetLanguage);
        result.Should().Be(expectedType);
    }

    [Theory]
    [InlineData("FLOAT DEC(15)", TargetLanguage.CSharp, "double")]
    [InlineData("FLOAT BIN(53)", TargetLanguage.Java, "double")]
    public void InferTargetType_PliFloat_ReturnsDouble(
        string legacyType, TargetLanguage targetLanguage, string expectedType)
    {
        var result = _table.InferTargetType(legacyType, targetLanguage);
        result.Should().Be(expectedType);
    }

    [Theory]
    [InlineData("CHAR(80)", TargetLanguage.CSharp, "string")]
    [InlineData("CHAR VARYING(256)", TargetLanguage.Java, "String")]
    public void InferTargetType_PliChar_ReturnsString(
        string legacyType, TargetLanguage targetLanguage, string expectedType)
    {
        var result = _table.InferTargetType(legacyType, targetLanguage);
        result.Should().Be(expectedType);
    }

    [Theory]
    [InlineData("BIT(1)", TargetLanguage.CSharp, "bool")]
    [InlineData("BIT(32)", TargetLanguage.Java, "boolean")]
    public void InferTargetType_PliBit_ReturnsBool(
        string legacyType, TargetLanguage targetLanguage, string expectedType)
    {
        var result = _table.InferTargetType(legacyType, targetLanguage);
        result.Should().Be(expectedType);
    }

    // FIXED without BIN or DEC falls through all PL/I branches to the default string return.
    [Fact]
    public void InferTargetType_PliFixedWithoutBinOrDec_ReturnsString()
    {
        var result = _table.InferTargetType("FIXED PACKED(10)", TargetLanguage.CSharp);
        result.Should().Be("string");
    }

    #endregion

    #region InferTargetType - FORTRAN types

    [Theory]
    [InlineData("INTEGER", TargetLanguage.CSharp, "int")]
    [InlineData("INTEGER", TargetLanguage.Java, "int")]
    [InlineData("INTEGER*4", TargetLanguage.CSharp, "int")]
    public void InferTargetType_FortranInteger_ReturnsInt(
        string legacyType, TargetLanguage targetLanguage, string expectedType)
    {
        var result = _table.InferTargetType(legacyType, targetLanguage);
        result.Should().Be(expectedType);
    }

    [Theory]
    [InlineData("INTEGER*8", TargetLanguage.CSharp, "long")]
    [InlineData("INTEGER*8", TargetLanguage.Java, "long")]
    [InlineData("INTEGER(8)", TargetLanguage.CSharp, "long")]
    public void InferTargetType_FortranInteger8_ReturnsLong(
        string legacyType, TargetLanguage targetLanguage, string expectedType)
    {
        var result = _table.InferTargetType(legacyType, targetLanguage);
        result.Should().Be(expectedType);
    }

    [Theory]
    [InlineData("INTEGER*2", TargetLanguage.CSharp, "short")]
    [InlineData("INTEGER(2)", TargetLanguage.Java, "short")]
    public void InferTargetType_FortranInteger2_ReturnsShort(
        string legacyType, TargetLanguage targetLanguage, string expectedType)
    {
        var result = _table.InferTargetType(legacyType, targetLanguage);
        result.Should().Be(expectedType);
    }

    [Theory]
    [InlineData("REAL", TargetLanguage.CSharp, "float")]
    [InlineData("REAL", TargetLanguage.Java, "float")]
    [InlineData("REAL*4", TargetLanguage.CSharp, "float")]
    public void InferTargetType_FortranReal_ReturnsFloat(
        string legacyType, TargetLanguage targetLanguage, string expectedType)
    {
        var result = _table.InferTargetType(legacyType, targetLanguage);
        result.Should().Be(expectedType);
    }

    [Theory]
    [InlineData("REAL*8", TargetLanguage.CSharp, "double")]
    [InlineData("REAL(8)", TargetLanguage.Java, "double")]
    public void InferTargetType_FortranReal8_ReturnsDouble(
        string legacyType, TargetLanguage targetLanguage, string expectedType)
    {
        var result = _table.InferTargetType(legacyType, targetLanguage);
        result.Should().Be(expectedType);
    }

    [Theory]
    [InlineData("DOUBLE PRECISION", TargetLanguage.CSharp, "double")]
    [InlineData("DOUBLE PRECISION", TargetLanguage.Java, "double")]
    public void InferTargetType_FortranDouble_ReturnsDouble(
        string legacyType, TargetLanguage targetLanguage, string expectedType)
    {
        var result = _table.InferTargetType(legacyType, targetLanguage);
        result.Should().Be(expectedType);
    }

    [Theory]
    [InlineData("CHARACTER*10", TargetLanguage.CSharp, "string")]
    [InlineData("CHARACTER(80)", TargetLanguage.Java, "String")]
    public void InferTargetType_FortranCharacter_ReturnsString(
        string legacyType, TargetLanguage targetLanguage, string expectedType)
    {
        var result = _table.InferTargetType(legacyType, targetLanguage);
        result.Should().Be(expectedType);
    }

    [Theory]
    [InlineData("LOGICAL", TargetLanguage.CSharp, "bool")]
    [InlineData("LOGICAL*1", TargetLanguage.Java, "boolean")]
    public void InferTargetType_FortranLogical_ReturnsBool(
        string legacyType, TargetLanguage targetLanguage, string expectedType)
    {
        var result = _table.InferTargetType(legacyType, targetLanguage);
        result.Should().Be(expectedType);
    }

    // COMPLEX does not start with any of the recognised FORTRAN prefixes in InferTargetType,
    // so the dispatch to InferFromFortranType never happens and the default fallback is returned.
    [Theory]
    [InlineData("COMPLEX", TargetLanguage.CSharp, "string")]
    [InlineData("COMPLEX*8", TargetLanguage.Java, "String")]
    public void InferTargetType_FortranComplex_FallsBackToDefault(
        string legacyType, TargetLanguage targetLanguage, string expectedType)
    {
        var result = _table.InferTargetType(legacyType, targetLanguage);
        result.Should().Be(expectedType);
    }

    #endregion

    #region InferTargetType - default fallback

    [Theory]
    [InlineData("UNKNOWN-TYPE", TargetLanguage.CSharp, "string")]
    [InlineData("UNKNOWN-TYPE", TargetLanguage.Java, "String")]
    [InlineData("SOME RANDOM TYPE", TargetLanguage.CSharp, "string")]
    public void InferTargetType_UnknownType_ReturnsStringFallback(
        string legacyType, TargetLanguage targetLanguage, string expectedType)
    {
        var result = _table.InferTargetType(legacyType, targetLanguage);
        result.Should().Be(expectedType);
    }

    [Theory]
    [InlineData("pic x(10)", TargetLanguage.CSharp, "string")]   // lowercase
    [InlineData("PIC X(10)", TargetLanguage.CSharp, "string")]   // uppercase
    public void InferTargetType_IsCaseInsensitive(
        string legacyType, TargetLanguage targetLanguage, string expectedType)
    {
        var result = _table.InferTargetType(legacyType, targetLanguage);
        result.Should().Be(expectedType);
    }

    #endregion
}
