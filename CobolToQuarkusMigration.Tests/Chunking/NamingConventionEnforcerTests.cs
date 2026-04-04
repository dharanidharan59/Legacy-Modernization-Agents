using Xunit;
using FluentAssertions;
using CobolToQuarkusMigration.Chunking.Core;
using CobolToQuarkusMigration.Models;

namespace CobolToQuarkusMigration.Tests.Chunking;

public class NamingConventionEnforcerTests
{
    private static NamingConventionEnforcer CreateEnforcer(
        string classNamePrefix = "",
        string classNameSuffix = "") =>
        new(new ConversionSettings
        {
            ClassNamePrefix = classNamePrefix,
            ClassNameSuffix = classNameSuffix
        });

    // -------------------------------------------------------------------------
    // ConvertNameDeterministic – ClassName
    // -------------------------------------------------------------------------

    [Fact]
    public void ConvertNameDeterministic_ClassName_ReturnsPascalCase()
    {
        var enforcer = CreateEnforcer();

        var result = enforcer.ConvertNameDeterministic(
            "VALIDATE-CUSTOMER-DATA", NameKind.ClassName, TargetLanguage.CSharp);

        result.Should().Be("ValidateCustomerData");
    }

    [Fact]
    public void ConvertNameDeterministic_ClassName_AppliesSuffix()
    {
        var enforcer = CreateEnforcer(classNameSuffix: "Service");

        var result = enforcer.ConvertNameDeterministic(
            "PAYMENT-PROCESSOR", NameKind.ClassName, TargetLanguage.CSharp);

        result.Should().Be("PaymentProcessorService");
    }

    [Fact]
    public void ConvertNameDeterministic_ClassName_AppliesPrefix()
    {
        var enforcer = CreateEnforcer(classNamePrefix: "Legacy");

        var result = enforcer.ConvertNameDeterministic(
            "CUSTOMER-ACCOUNT", NameKind.ClassName, TargetLanguage.CSharp);

        result.Should().Be("LegacyCustomerAccount");
    }

    [Theory]
    [InlineData("WS-CUSTOMER-NAME", "CustomerName")]
    [InlineData("LS-ACCOUNT-BALANCE", "AccountBalance")]
    [InlineData("WK-TEMP-VALUE", "TempValue")]
    [InlineData("LK-INPUT-RECORD", "InputRecord")]
    [InlineData("FD-FILE-DESC", "FileDesc")]
    [InlineData("SD-SORT-FILE", "SortFile")]
    public void ConvertNameDeterministic_ClassName_StripsCommonCOBOLPrefixes(
        string input, string expected)
    {
        var enforcer = CreateEnforcer();

        var result = enforcer.ConvertNameDeterministic(
            input, NameKind.ClassName, TargetLanguage.CSharp);

        result.Should().Be(expected);
    }

    // -------------------------------------------------------------------------
    // ConvertNameDeterministic – MethodName / FieldName / ParameterName
    // -------------------------------------------------------------------------

    [Fact]
    public void ConvertNameDeterministic_MethodName_ReturnsCamelCase()
    {
        var enforcer = CreateEnforcer();

        var result = enforcer.ConvertNameDeterministic(
            "VALIDATE-CUSTOMER-DATA", NameKind.MethodName, TargetLanguage.CSharp);

        result.Should().Be("validateCustomerData");
    }

    [Fact]
    public void ConvertNameDeterministic_FieldName_ReturnsCamelCase()
    {
        var enforcer = CreateEnforcer();

        var result = enforcer.ConvertNameDeterministic(
            "ACCOUNT-BALANCE", NameKind.FieldName, TargetLanguage.CSharp);

        result.Should().Be("accountBalance");
    }

    [Fact]
    public void ConvertNameDeterministic_ParameterName_ReturnsCamelCase()
    {
        var enforcer = CreateEnforcer();

        var result = enforcer.ConvertNameDeterministic(
            "INPUT-RECORD", NameKind.ParameterName, TargetLanguage.Java);

        result.Should().Be("inputRecord");
    }

    // -------------------------------------------------------------------------
    // ConvertNameDeterministic – PropertyName / EnumMemberName
    // -------------------------------------------------------------------------

    [Fact]
    public void ConvertNameDeterministic_PropertyName_ReturnsPascalCase()
    {
        var enforcer = CreateEnforcer();

        var result = enforcer.ConvertNameDeterministic(
            "ACCOUNT-BALANCE", NameKind.PropertyName, TargetLanguage.CSharp);

        result.Should().Be("AccountBalance");
    }

    [Fact]
    public void ConvertNameDeterministic_EnumMemberName_ReturnsPascalCase()
    {
        var enforcer = CreateEnforcer();

        var result = enforcer.ConvertNameDeterministic(
            "STATUS-ACTIVE", NameKind.EnumMemberName, TargetLanguage.CSharp);

        result.Should().Be("StatusActive");
    }

    // -------------------------------------------------------------------------
    // ConvertNameDeterministic – ConstantName
    // -------------------------------------------------------------------------

    [Fact]
    public void ConvertNameDeterministic_ConstantName_ReturnsUpperSnakeCase()
    {
        var enforcer = CreateEnforcer();

        var result = enforcer.ConvertNameDeterministic(
            "MAX-RETRY-COUNT", NameKind.ConstantName, TargetLanguage.CSharp);

        result.Should().Be("MAX_RETRY_COUNT");
    }

    // -------------------------------------------------------------------------
    // ConvertNameDeterministic – reserved-word escaping
    // -------------------------------------------------------------------------

    [Fact]
    public void ConvertNameDeterministic_CSharpReservedWord_UsesAtPrefix()
    {
        var enforcer = CreateEnforcer();

        // "CLASS" as a method name would produce "class" (camelCase of single word),
        // which is reserved in C# → should be escaped with @
        var result = enforcer.ConvertNameDeterministic(
            "CLASS", NameKind.MethodName, TargetLanguage.CSharp);

        result.Should().Be("@class");
    }

    [Fact]
    public void ConvertNameDeterministic_JavaReservedWord_AppendsUnderscore()
    {
        var enforcer = CreateEnforcer();

        var result = enforcer.ConvertNameDeterministic(
            "CLASS", NameKind.MethodName, TargetLanguage.Java);

        result.Should().Be("class_");
    }

    [Fact]
    public void ConvertNameDeterministic_NonReservedWord_IsNotEscaped()
    {
        var enforcer = CreateEnforcer();

        var result = enforcer.ConvertNameDeterministic(
            "PROCESS-PAYMENT", NameKind.MethodName, TargetLanguage.CSharp);

        result.Should().NotStartWith("@");
        result.Should().NotEndWith("_");
    }

    // -------------------------------------------------------------------------
    // ConvertNameDeterministic – edge cases
    // -------------------------------------------------------------------------

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void ConvertNameDeterministic_NullOrWhitespace_ReturnsEmpty(string input)
    {
        var enforcer = CreateEnforcer();

        var result = enforcer.ConvertNameDeterministic(
            input, NameKind.ClassName, TargetLanguage.CSharp);

        result.Should().BeEmpty();
    }

    [Fact]
    public void ConvertNameDeterministic_UnderscoreSeparators_AreHandled()
    {
        var enforcer = CreateEnforcer();

        var result = enforcer.ConvertNameDeterministic(
            "CALC_TAX_AMOUNT", NameKind.MethodName, TargetLanguage.CSharp);

        result.Should().Be("calcTaxAmount");
    }

    // -------------------------------------------------------------------------
    // ValidateName
    // -------------------------------------------------------------------------

    [Theory]
    [InlineData("CustomerAccount", NameKind.ClassName, true)]
    [InlineData("customerAccount", NameKind.ClassName, false)]   // must start with upper
    [InlineData("123Invalid", NameKind.ClassName, false)]
    public void ValidateName_ClassName_ReturnsExpectedResult(
        string name, NameKind kind, bool expected)
    {
        var enforcer = CreateEnforcer();

        enforcer.ValidateName(name, kind).Should().Be(expected);
    }

    [Theory]
    [InlineData("processPayment", NameKind.MethodName, true)]
    [InlineData("ProcessPayment", NameKind.MethodName, false)]   // must start with lower
    [InlineData("", NameKind.MethodName, false)]
    public void ValidateName_MethodName_ReturnsExpectedResult(
        string name, NameKind kind, bool expected)
    {
        var enforcer = CreateEnforcer();

        enforcer.ValidateName(name, kind).Should().Be(expected);
    }

    [Theory]
    [InlineData("MAX_RETRY_COUNT", NameKind.ConstantName, true)]
    [InlineData("maxRetryCount", NameKind.ConstantName, false)]
    public void ValidateName_ConstantName_ReturnsExpectedResult(
        string name, NameKind kind, bool expected)
    {
        var enforcer = CreateEnforcer();

        enforcer.ValidateName(name, kind).Should().Be(expected);
    }

    [Fact]
    public void ValidateName_NullOrWhitespace_ReturnsFalse()
    {
        var enforcer = CreateEnforcer();

        enforcer.ValidateName("", NameKind.ClassName).Should().BeFalse();
        enforcer.ValidateName("   ", NameKind.ClassName).Should().BeFalse();
    }

    // -------------------------------------------------------------------------
    // SuggestCorrectedName
    // -------------------------------------------------------------------------

    [Fact]
    public void SuggestCorrectedName_InvalidClassName_ReturnsCorrectedPascalCase()
    {
        var enforcer = CreateEnforcer();

        // An invalid lowercase camelCase name for a class kind
        var suggestion = enforcer.SuggestCorrectedName(
            "VALIDATE-ACCOUNT", NameKind.ClassName, TargetLanguage.CSharp);

        suggestion.Should().Be("ValidateAccount");
        enforcer.ValidateName(suggestion, NameKind.ClassName).Should().BeTrue();
    }

    [Fact]
    public void SuggestCorrectedName_InvalidMethodName_ReturnsCorrectedCamelCase()
    {
        var enforcer = CreateEnforcer();

        var suggestion = enforcer.SuggestCorrectedName(
            "CALCULATE-TAX", NameKind.MethodName, TargetLanguage.Java);

        suggestion.Should().Be("calculateTax");
        enforcer.ValidateName(suggestion, NameKind.MethodName).Should().BeTrue();
    }
}
