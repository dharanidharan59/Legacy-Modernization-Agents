using Xunit;
using FluentAssertions;
using CobolToQuarkusMigration.Helpers;

namespace CobolToQuarkusMigration.Tests.Helpers;

public class NamingHelperTests
{
    #region ToPascalCase

    [Theory]
    [InlineData("my_var", "MyVar")]
    [InlineData("ABC-DEF", "AbcDef")]
    [InlineData("hello world", "HelloWorld")]
    [InlineData("already", "Already")]
    [InlineData("RGNB649", "Rgnb649")]
    public void ToPascalCase_VariousInputs_ReturnsExpected(string input, string expected)
    {
        NamingHelper.ToPascalCase(input).Should().Be(expected);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void ToPascalCase_EmptyOrWhitespace_ReturnsEmpty(string input)
    {
        NamingHelper.ToPascalCase(input).Should().BeEmpty();
    }

    [Fact]
    public void ToPascalCase_SpecialCharsOnly_ReturnsEmpty()
    {
        NamingHelper.ToPascalCase("---___").Should().BeEmpty();
    }

    #endregion

    #region DeriveClassNameFromCobolFile

    [Theory]
    [InlineData("RGNB649.cbl", "Rgnb649")]
    [InlineData("synthetic_50k_loc_cobol.cbl", "Synthetic50kLocCobol")]
    [InlineData("CUSTOMER-PROCESS.cbl", "CustomerProcess")]
    public void DeriveClassNameFromCobolFile_ValidFilenames_ReturnsCorrectClassName(string filename, string expected)
    {
        NamingHelper.DeriveClassNameFromCobolFile(filename).Should().Be(expected);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void DeriveClassNameFromCobolFile_EmptyOrWhitespace_ReturnsFallback(string filename)
    {
        NamingHelper.DeriveClassNameFromCobolFile(filename).Should().Be("ConvertedCobolProgram");
    }

    [Fact]
    public void DeriveClassNameFromCobolFile_StartsWithDigit_PrependsCobol()
    {
        // File like "123program.cbl" would produce a name starting with a digit
        NamingHelper.DeriveClassNameFromCobolFile("123program.cbl").Should().StartWith("Cobol");
    }

    [Fact]
    public void DeriveClassNameFromCobolFile_PathIncluded_UsesFilenameOnly()
    {
        var result = NamingHelper.DeriveClassNameFromCobolFile("/some/path/CUSTOMER.cbl");
        result.Should().Be("Customer");
    }

    [Fact]
    public void DeriveClassNameFromCobolFile_NoExtension_WorksCorrectly()
    {
        var result = NamingHelper.DeriveClassNameFromCobolFile("CUSTOMER");
        result.Should().Be("Customer");
    }

    #endregion

    #region GetFallbackClassName

    [Fact]
    public void GetFallbackClassName_ValidFile_AppendsFallback()
    {
        var result = NamingHelper.GetFallbackClassName("CUSTOMER.cbl");
        result.Should().Be("CustomerFallback");
    }

    [Fact]
    public void GetFallbackClassName_EmptyFile_ReturnsFallback()
    {
        var result = NamingHelper.GetFallbackClassName("");
        result.Should().Be("ConvertedCobolProgramFallback");
    }

    #endregion

    #region GetOutputFileName

    [Fact]
    public void GetOutputFileName_CSharpExtension_ReturnsCorrectFilename()
    {
        var result = NamingHelper.GetOutputFileName("CUSTOMER.cbl", ".cs");
        result.Should().Be("Customer.cs");
    }

    [Fact]
    public void GetOutputFileName_JavaExtension_ReturnsCorrectFilename()
    {
        var result = NamingHelper.GetOutputFileName("RGNB649.cbl", ".java");
        result.Should().Be("Rgnb649.java");
    }

    #endregion

    #region IsValidIdentifier

    [Theory]
    [InlineData("ValidName", true)]
    [InlineData("_validName", true)]
    [InlineData("valid123", true)]
    [InlineData("123invalid", false)]
    [InlineData("invalid-name", false)]
    [InlineData("invalid.name", false)]
    [InlineData("invalid name", false)]
    public void IsValidIdentifier_VariousInputs_ReturnsExpected(string identifier, bool expected)
    {
        NamingHelper.IsValidIdentifier(identifier).Should().Be(expected);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void IsValidIdentifier_EmptyOrWhitespace_ReturnsFalse(string identifier)
    {
        NamingHelper.IsValidIdentifier(identifier).Should().BeFalse();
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
    [InlineData("Rgnb649", false)]   // Short and has a number → not semantic
    public void IsSemanticClassName_VariousNames_ReturnsExpected(string className, bool expected)
    {
        NamingHelper.IsSemanticClassName(className).Should().Be(expected);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void IsSemanticClassName_EmptyOrWhitespace_ReturnsFalse(string className)
    {
        NamingHelper.IsSemanticClassName(className).Should().BeFalse();
    }

    #endregion

    #region ExtractCSharpClassName

    [Fact]
    public void ExtractCSharpClassName_ValidCode_ReturnsExtractedName()
    {
        var code = "public class CustomerService {\n  public void Process() {}\n}";
        var result = NamingHelper.ExtractCSharpClassName(code, "CUSTOMER.cbl");
        result.Should().Be("CustomerService");
    }

    [Fact]
    public void ExtractCSharpClassName_GenericName_FallsBackToFilename()
    {
        var code = "public class ConvertedCobolProgram {\n}";
        var result = NamingHelper.ExtractCSharpClassName(code, "RGNB649.cbl");
        result.Should().Be("Rgnb649");
    }

    [Fact]
    public void ExtractCSharpClassName_EmptyCode_FallsBackToFilename()
    {
        var result = NamingHelper.ExtractCSharpClassName(string.Empty, "CUSTOMER.cbl");
        result.Should().Be("Customer");
    }

    #endregion

    #region ExtractJavaClassName

    [Fact]
    public void ExtractJavaClassName_ValidCode_ReturnsExtractedName()
    {
        var code = "public class OrderProcessor {\n  public void run() {}\n}";
        var result = NamingHelper.ExtractJavaClassName(code, "ORDER.cbl");
        result.Should().Be("OrderProcessor");
    }

    [Fact]
    public void ExtractJavaClassName_NonPublicClass_ExtractsName()
    {
        var code = "class PaymentHandler {\n}";
        var result = NamingHelper.ExtractJavaClassName(code, "PAYMENT.cbl");
        result.Should().Be("PaymentHandler");
    }

    [Fact]
    public void ExtractJavaClassName_GenericConvertedCobolProgramName_FallsBackToFilename()
    {
        var code = "public class ConvertedCobolProgram {\n}";
        var result = NamingHelper.ExtractJavaClassName(code, "PROCESS.cbl");
        result.Should().Be("Process");
    }

    #endregion

    #region ReplaceGenericClassName

    [Fact]
    public void ReplaceGenericClassName_ReplacesClassDeclaration()
    {
        var code = "public class ConvertedCobolProgram {\n  public ConvertedCobolProgram() {}\n}";
        var result = NamingHelper.ReplaceGenericClassName(code, "ConvertedCobolProgram", "CustomerService");
        result.Should().Contain("class CustomerService");
    }

    [Fact]
    public void ReplaceGenericClassName_SameNames_ReturnsOriginal()
    {
        var code = "public class CustomerService {}";
        var result = NamingHelper.ReplaceGenericClassName(code, "CustomerService", "CustomerService");
        result.Should().Be(code);
    }

    [Fact]
    public void ReplaceGenericClassName_ReplacesConstructorCall()
    {
        var code = "var obj = new ConvertedCobolProgram();";
        var result = NamingHelper.ReplaceGenericClassName(code, "ConvertedCobolProgram", "CustomerService");
        result.Should().Contain("new CustomerService()");
    }

    #endregion
}
