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
    [InlineData("alreadyPascal", "Alreadypascal")]
    [InlineData("VALIDATE-CUSTOMER-DATA", "ValidateCustomerData")]
    public void ToPascalCase_WithSeparators_ConvertsCorrectly(string input, string expected)
    {
        NamingHelper.ToPascalCase(input).Should().Be(expected);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void ToPascalCase_WithNullOrWhitespace_ReturnsEmpty(string? input)
    {
        NamingHelper.ToPascalCase(input!).Should().BeEmpty();
    }

    [Fact]
    public void ToPascalCase_WithOnlySpecialChars_ReturnsEmpty()
    {
        NamingHelper.ToPascalCase("---___").Should().BeEmpty();
    }

    [Fact]
    public void ToPascalCase_SingleChar_UppercasesIt()
    {
        NamingHelper.ToPascalCase("a").Should().Be("A");
    }

    #endregion

    #region DeriveClassNameFromCobolFile

    [Theory]
    [InlineData("RGNB649.cbl", "Rgnb649")]
    [InlineData("synthetic_50k_loc_cobol.cbl", "Synthetic50kLocCobol")]
    [InlineData("customer-data.cob", "CustomerData")]
    [InlineData("PAYROLL.CBL", "Payroll")]
    public void DeriveClassNameFromCobolFile_WithVariousNames_ConvertsCorrectly(string input, string expected)
    {
        NamingHelper.DeriveClassNameFromCobolFile(input).Should().Be(expected);
    }

    [Fact]
    public void DeriveClassNameFromCobolFile_WithEmptyExtension_ReturnsFallback()
    {
        NamingHelper.DeriveClassNameFromCobolFile(".cbl").Should().Be("ConvertedCobolProgram");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void DeriveClassNameFromCobolFile_WithEmptyOrWhitespace_ReturnsFallback(string input)
    {
        NamingHelper.DeriveClassNameFromCobolFile(input).Should().Be("ConvertedCobolProgram");
    }

    [Fact]
    public void DeriveClassNameFromCobolFile_StartsWithDigit_PrependsCobol()
    {
        // A name like "123test.cbl" starts with a digit - should prepend "Cobol"
        NamingHelper.DeriveClassNameFromCobolFile("123test.cbl").Should().StartWith("Cobol");
    }

    [Fact]
    public void DeriveClassNameFromCobolFile_WithPath_UsesFilenameOnly()
    {
        NamingHelper.DeriveClassNameFromCobolFile("/some/path/MYPROGRAM.cbl").Should().Be("Myprogram");
    }

    #endregion

    #region GetFallbackClassName

    [Fact]
    public void GetFallbackClassName_AppendsFallbackSuffix()
    {
        var result = NamingHelper.GetFallbackClassName("RGNB649.cbl");
        result.Should().Be("Rgnb649Fallback");
    }

    [Fact]
    public void GetFallbackClassName_EmptyInput_ReturnsFallbackOfFallback()
    {
        var result = NamingHelper.GetFallbackClassName("");
        result.Should().Be("ConvertedCobolProgramFallback");
    }

    #endregion

    #region GetOutputFileName

    [Theory]
    [InlineData("RGNB649.cbl", ".cs", "Rgnb649.cs")]
    [InlineData("customer_data.cbl", ".java", "CustomerData.java")]
    public void GetOutputFileName_WithExtension_ReturnsClassNamePlusExtension(string cobolFile, string ext, string expected)
    {
        NamingHelper.GetOutputFileName(cobolFile, ext).Should().Be(expected);
    }

    #endregion

    #region IsValidIdentifier

    [Theory]
    [InlineData("MyClass", true)]
    [InlineData("_privateField", true)]
    [InlineData("camelCase123", true)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData("123StartWithDigit", false)]
    [InlineData("has-hyphen", false)]
    [InlineData("has space", false)]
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
    [InlineData("DataTransformer", true)]
    [InlineData("ConvertedCobolProgram", false)]
    [InlineData("Program", false)]
    [InlineData("Main", false)]
    [InlineData("Rgnb649", false)]  // Short with number
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsSemanticClassName_VariousInputs_ReturnsExpected(string? input, bool expected)
    {
        NamingHelper.IsSemanticClassName(input!).Should().Be(expected);
    }

    [Fact]
    public void IsSemanticClassName_MultiWordPascalWithoutNumbers_ReturnsTrue()
    {
        // At least 2 capitals and length >= 10 with no digits
        NamingHelper.IsSemanticClassName("InvoiceReport").Should().BeTrue();
    }

    #endregion

    #region ExtractCSharpClassName

    [Fact]
    public void ExtractCSharpClassName_WithValidClassDeclaration_ExtractsName()
    {
        var code = "public class PaymentProcessor : IProcessor\n{\n}";
        NamingHelper.ExtractCSharpClassName(code, "fallback.cbl").Should().Be("PaymentProcessor");
    }

    [Fact]
    public void ExtractCSharpClassName_WithGenericClassName_FallsBackToCobolFilename()
    {
        var code = "public class ConvertedCobolProgram\n{\n}";
        NamingHelper.ExtractCSharpClassName(code, "RGNB649.cbl").Should().Be("Rgnb649");
    }

    [Fact]
    public void ExtractCSharpClassName_WithNoClassDeclaration_FallsBackToCobolFilename()
    {
        var code = "// just a comment";
        NamingHelper.ExtractCSharpClassName(code, "PAYROLL.cbl").Should().Be("Payroll");
    }

    #endregion

    #region ExtractJavaClassName

    [Fact]
    public void ExtractJavaClassName_WithPublicClassDeclaration_ExtractsName()
    {
        var code = "public class CustomerService {\n}";
        NamingHelper.ExtractJavaClassName(code, "fallback.cbl").Should().Be("CustomerService");
    }

    [Fact]
    public void ExtractJavaClassName_WithPackagePrivateClass_ExtractsName()
    {
        var code = "class InvoiceHandler {\n}";
        NamingHelper.ExtractJavaClassName(code, "fallback.cbl").Should().Be("InvoiceHandler");
    }

    [Fact]
    public void ExtractJavaClassName_WithNoClassDeclaration_FallsBackToCobolFilename()
    {
        var code = "import java.util.List;\n// just imports, no type definition";
        NamingHelper.ExtractJavaClassName(code, "PAYROLL.cbl").Should().Be("Payroll");
    }

    #endregion

    #region ReplaceGenericClassName

    [Fact]
    public void ReplaceGenericClassName_ReplacesClassDeclaration()
    {
        var code = "public class ConvertedCobolProgram { new ConvertedCobolProgram(); ConvertedCobolProgram() }";
        var result = NamingHelper.ReplaceGenericClassName(code, "ConvertedCobolProgram", "Rgnb649");
        result.Should().Contain("class Rgnb649");
        result.Should().Contain("new Rgnb649");
        result.Should().NotContain("class ConvertedCobolProgram");
    }

    [Fact]
    public void ReplaceGenericClassName_SameNameAsUnique_ReturnsUnchanged()
    {
        var code = "public class MyClass { }";
        var result = NamingHelper.ReplaceGenericClassName(code, "MyClass", "MyClass");
        result.Should().Be(code);
    }

    #endregion
}
