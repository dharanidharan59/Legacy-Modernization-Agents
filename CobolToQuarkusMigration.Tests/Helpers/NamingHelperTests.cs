using Xunit;
using FluentAssertions;
using CobolToQuarkusMigration.Helpers;

namespace CobolToQuarkusMigration.Tests.Helpers;

public class NamingHelperTests
{
    #region ToPascalCase

    [Fact]
    public void ToPascalCase_WithUnderscore_CapitalizesAfterUnderscore()
    {
        var result = NamingHelper.ToPascalCase("my_var");
        result.Should().Be("MyVar");
    }

    [Fact]
    public void ToPascalCase_WithHyphen_CapitalizesAfterHyphen()
    {
        var result = NamingHelper.ToPascalCase("ABC-DEF");
        result.Should().Be("AbcDef");
    }

    [Fact]
    public void ToPascalCase_WithNullOrWhiteSpace_ReturnsEmpty()
    {
        NamingHelper.ToPascalCase(null!).Should().Be(string.Empty);
        NamingHelper.ToPascalCase("").Should().Be(string.Empty);
        NamingHelper.ToPascalCase("   ").Should().Be(string.Empty);
    }

    [Fact]
    public void ToPascalCase_AllUppercase_ConvertsCorrectly()
    {
        var result = NamingHelper.ToPascalCase("HELLO");
        result.Should().Be("Hello");
    }

    [Fact]
    public void ToPascalCase_WithNumbers_PreservesNumbers()
    {
        var result = NamingHelper.ToPascalCase("abc123");
        result.Should().Be("Abc123");
    }

    [Fact]
    public void ToPascalCase_OnlySpecialChars_ReturnsEmpty()
    {
        var result = NamingHelper.ToPascalCase("---___");
        result.Should().Be(string.Empty);
    }

    #endregion

    #region DeriveClassNameFromCobolFile

    [Theory]
    [InlineData("RGNB649.cbl", "Rgnb649")]
    [InlineData("synthetic_50k_loc_cobol.cbl", "Synthetic50kLocCobol")]
    [InlineData("MY-COBOL-PROGRAM.CBL", "MyCobolProgram")]
    public void DeriveClassNameFromCobolFile_ValidFilename_ReturnsExpected(string input, string expected)
    {
        var result = NamingHelper.DeriveClassNameFromCobolFile(input);
        result.Should().Be(expected);
    }

    [Fact]
    public void DeriveClassNameFromCobolFile_FilenameStartsWithDigit_PrefixesCobol()
    {
        var result = NamingHelper.DeriveClassNameFromCobolFile("123program.cbl");
        result.Should().StartWith("Cobol");
    }

    [Fact]
    public void DeriveClassNameFromCobolFile_EmptyOrWhiteSpaceName_ReturnsFallback()
    {
        NamingHelper.DeriveClassNameFromCobolFile("").Should().Be("ConvertedCobolProgram");
        NamingHelper.DeriveClassNameFromCobolFile(".cbl").Should().Be("ConvertedCobolProgram");
    }

    [Fact]
    public void DeriveClassNameFromCobolFile_WithPathPrefix_UsesOnlyFilename()
    {
        var result = NamingHelper.DeriveClassNameFromCobolFile("/some/path/CUSTOMER.cbl");
        result.Should().Be("Customer");
    }

    #endregion

    #region GetFallbackClassName

    [Fact]
    public void GetFallbackClassName_ValidFilename_AppendsFallback()
    {
        var result = NamingHelper.GetFallbackClassName("RGNB649.cbl");
        result.Should().Be("Rgnb649Fallback");
    }

    #endregion

    #region GetOutputFileName

    [Fact]
    public void GetOutputFileName_CSharpExtension_ReturnsCorrectName()
    {
        var result = NamingHelper.GetOutputFileName("CUSTOMER.cbl", ".cs");
        result.Should().Be("Customer.cs");
    }

    [Fact]
    public void GetOutputFileName_JavaExtension_ReturnsCorrectName()
    {
        var result = NamingHelper.GetOutputFileName("ORDER_PROC.cbl", ".java");
        result.Should().Be("OrderProc.java");
    }

    #endregion

    #region IsValidIdentifier

    [Theory]
    [InlineData("ValidName", true)]
    [InlineData("_privateField", true)]
    [InlineData("name123", true)]
    [InlineData("123invalid", false)]
    [InlineData("has-hyphen", false)]
    [InlineData("has space", false)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    public void IsValidIdentifier_VariousInputs_ReturnsExpected(string input, bool expected)
    {
        NamingHelper.IsValidIdentifier(input).Should().Be(expected);
    }

    [Fact]
    public void IsValidIdentifier_NullInput_ReturnsFalse()
    {
        NamingHelper.IsValidIdentifier(null!).Should().BeFalse();
    }

    #endregion

    #region IsSemanticClassName

    [Theory]
    [InlineData("PaymentBatchValidator", true)]
    [InlineData("CustomerAccountService", true)]
    [InlineData("OrderProcessor", true)]
    [InlineData("ConvertedCobolProgram", false)]
    [InlineData("CobolProgram", false)]
    [InlineData("Program", false)]
    [InlineData("Rgnb649", false)] // filename-derived with number
    [InlineData("", false)]
    public void IsSemanticClassName_VariousNames_ReturnsExpected(string input, bool expected)
    {
        NamingHelper.IsSemanticClassName(input).Should().Be(expected);
    }

    [Fact]
    public void IsSemanticClassName_NullInput_ReturnsFalse()
    {
        NamingHelper.IsSemanticClassName(null!).Should().BeFalse();
    }

    [Theory]
    [InlineData("Service")]
    [InlineData("Processor")]
    [InlineData("Handler")]
    [InlineData("Validator")]
    [InlineData("Repository")]
    public void IsSemanticClassName_WithSemanticSuffix_ReturnsTrue(string suffix)
    {
        NamingHelper.IsSemanticClassName("Domain" + suffix).Should().BeTrue();
    }

    #endregion

    #region ExtractCSharpClassName

    [Fact]
    public void ExtractCSharpClassName_ValidClassDeclaration_ReturnsExtractedName()
    {
        var code = "public class PaymentService\n{\n}\n";
        var result = NamingHelper.ExtractCSharpClassName(code, "PAYMENT.cbl");
        result.Should().Be("PaymentService");
    }

    [Fact]
    public void ExtractCSharpClassName_GenericClassName_FallsBackToFilename()
    {
        var code = "public class ConvertedCobolProgram\n{\n}\n";
        var result = NamingHelper.ExtractCSharpClassName(code, "RGNB649.cbl");
        result.Should().Be("Rgnb649");
    }

    [Fact]
    public void ExtractCSharpClassName_NoClassDeclaration_FallsBackToFilename()
    {
        var code = "// Just some comments\nint x = 1;";
        var result = NamingHelper.ExtractCSharpClassName(code, "MYCOBOL.cbl");
        result.Should().Be("Mycobol");
    }

    #endregion

    #region ExtractJavaClassName

    [Fact]
    public void ExtractJavaClassName_PublicClassDeclaration_ReturnsExtractedName()
    {
        var code = "public class OrderProcessor {\n}\n";
        var result = NamingHelper.ExtractJavaClassName(code, "ORDER.cbl");
        result.Should().Be("OrderProcessor");
    }

    [Fact]
    public void ExtractJavaClassName_GenericClassName_FallsBackToFilename()
    {
        var code = "public class ConvertedCobolProgram {\n}\n";
        var result = NamingHelper.ExtractJavaClassName(code, "CUST.cbl");
        result.Should().Be("Cust");
    }

    [Fact]
    public void ExtractJavaClassName_ClassWithoutPublic_StillExtractsName()
    {
        var code = "class CustomerValidator {\n}\n";
        var result = NamingHelper.ExtractJavaClassName(code, "FALLBACK.cbl");
        result.Should().Be("CustomerValidator");
    }

    #endregion

    #region ReplaceGenericClassName

    [Fact]
    public void ReplaceGenericClassName_SameNames_ReturnsOriginalCode()
    {
        var code = "class MyClass {}";
        var result = NamingHelper.ReplaceGenericClassName(code, "MyClass", "MyClass");
        result.Should().Be(code);
    }

    [Fact]
    public void ReplaceGenericClassName_DifferentNames_ReplacesClassDeclaration()
    {
        var code = "public class ConvertedCobolProgram\n{\n    public ConvertedCobolProgram() {}\n    new ConvertedCobolProgram();\n    ConvertedCobolProgram();\n}";
        var result = NamingHelper.ReplaceGenericClassName(code, "ConvertedCobolProgram", "Rgnb649");

        result.Should().Contain("class Rgnb649");
        result.Should().Contain("new Rgnb649()");
        result.Should().NotContain("class ConvertedCobolProgram");
    }

    #endregion
}
