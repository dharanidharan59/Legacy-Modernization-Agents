using Xunit;
using FluentAssertions;
using CobolToQuarkusMigration.Chunking.Core;
using CobolToQuarkusMigration.Models;

namespace CobolToQuarkusMigration.Tests.Chunking.Core;

public class NamingConventionEnforcerTests
{
    private static NamingConventionEnforcer CreateEnforcer(
        string classNamePrefix = "",
        string classNameSuffix = "")
    {
        var settings = new ConversionSettings
        {
            ClassNamePrefix = classNamePrefix,
            ClassNameSuffix = classNameSuffix
        };
        return new NamingConventionEnforcer(settings);
    }

    #region ConvertNameDeterministic - NameKind variations

    [Fact]
    public void ConvertNameDeterministic_ClassName_ReturnsPascalCase()
    {
        var enforcer = CreateEnforcer();
        var result = enforcer.ConvertNameDeterministic("VALIDATE-CUSTOMER-DATA", NameKind.ClassName, TargetLanguage.CSharp);
        result.Should().Be("ValidateCustomerData");
    }

    [Fact]
    public void ConvertNameDeterministic_MethodName_ReturnsCamelCase()
    {
        var enforcer = CreateEnforcer();
        var result = enforcer.ConvertNameDeterministic("PROCESS-ORDER", NameKind.MethodName, TargetLanguage.CSharp);
        result.Should().Be("processOrder");
    }

    [Fact]
    public void ConvertNameDeterministic_PropertyName_ReturnsPascalCase()
    {
        var enforcer = CreateEnforcer();
        var result = enforcer.ConvertNameDeterministic("CUSTOMER-ID", NameKind.PropertyName, TargetLanguage.CSharp);
        result.Should().Be("CustomerId");
    }

    [Fact]
    public void ConvertNameDeterministic_FieldName_ReturnsCamelCase()
    {
        var enforcer = CreateEnforcer();
        var result = enforcer.ConvertNameDeterministic("ACCOUNT-NUMBER", NameKind.FieldName, TargetLanguage.CSharp);
        result.Should().Be("accountNumber");
    }

    [Fact]
    public void ConvertNameDeterministic_ParameterName_ReturnsCamelCase()
    {
        var enforcer = CreateEnforcer();
        var result = enforcer.ConvertNameDeterministic("INPUT-VALUE", NameKind.ParameterName, TargetLanguage.CSharp);
        result.Should().Be("inputValue");
    }

    [Fact]
    public void ConvertNameDeterministic_ConstantName_ReturnsUpperSnakeCase()
    {
        var enforcer = CreateEnforcer();
        var result = enforcer.ConvertNameDeterministic("MAX-RETRIES", NameKind.ConstantName, TargetLanguage.CSharp);
        result.Should().Be("MAX_RETRIES");
    }

    [Fact]
    public void ConvertNameDeterministic_EnumMemberName_ReturnsPascalCase()
    {
        var enforcer = CreateEnforcer();
        var result = enforcer.ConvertNameDeterministic("STATUS-ACTIVE", NameKind.EnumMemberName, TargetLanguage.CSharp);
        result.Should().Be("StatusActive");
    }

    #endregion

    #region ConvertNameDeterministic - edge cases

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void ConvertNameDeterministic_EmptyOrWhitespace_ReturnsEmpty(string input)
    {
        var enforcer = CreateEnforcer();
        var result = enforcer.ConvertNameDeterministic(input, NameKind.MethodName, TargetLanguage.CSharp);
        result.Should().BeEmpty();
    }

    [Fact]
    public void ConvertNameDeterministic_UnderscoreSeparated_WorksCorrectly()
    {
        var enforcer = CreateEnforcer();
        var result = enforcer.ConvertNameDeterministic("PROCESS_PAYMENT_DATA", NameKind.MethodName, TargetLanguage.CSharp);
        result.Should().Be("processPaymentData");
    }

    [Fact]
    public void ConvertNameDeterministic_SingleWord_WorksCorrectly()
    {
        var enforcer = CreateEnforcer();
        var result = enforcer.ConvertNameDeterministic("CUSTOMER", NameKind.ClassName, TargetLanguage.CSharp);
        result.Should().Be("Customer");
    }

    #endregion

    #region ConvertNameDeterministic - COBOL prefix stripping

    [Theory]
    [InlineData("WS-CUSTOMER-ID")]
    [InlineData("LS-ACCOUNT-NUMBER")]
    [InlineData("WK-TOTAL-AMOUNT")]
    [InlineData("LK-INPUT-VALUE")]
    [InlineData("FD-FILE-NAME")]
    [InlineData("SD-SORT-KEY")]
    public void ConvertNameDeterministic_StripsCOBOLPrefixes(string cobolName)
    {
        var enforcer = CreateEnforcer();
        var result = enforcer.ConvertNameDeterministic(cobolName, NameKind.MethodName, TargetLanguage.CSharp);
        // Should not start with the prefix (WS, LS, etc.) after stripping
        result.Should().NotStartWith("ws");
        result.Should().NotStartWith("ls");
        result.Should().NotStartWith("wk");
        result.Should().NotStartWith("lk");
        result.Should().NotStartWith("fd");
        result.Should().NotStartWith("sd");
    }

    [Fact]
    public void ConvertNameDeterministic_WSPrefix_StripsPrefix()
    {
        var enforcer = CreateEnforcer();
        var result = enforcer.ConvertNameDeterministic("WS-CUSTOMER-ID", NameKind.MethodName, TargetLanguage.CSharp);
        result.Should().Be("customerId");
    }

    #endregion

    #region ConvertNameDeterministic - class name prefix/suffix

    [Fact]
    public void ConvertNameDeterministic_WithClassNameSuffix_AppendsSuffix()
    {
        var enforcer = CreateEnforcer(classNameSuffix: "Service");
        var result = enforcer.ConvertNameDeterministic("CUSTOMER-DATA", NameKind.ClassName, TargetLanguage.CSharp);
        result.Should().Be("CustomerDataService");
    }

    [Fact]
    public void ConvertNameDeterministic_WithClassNamePrefix_PrependsPrefix()
    {
        var enforcer = CreateEnforcer(classNamePrefix: "Legacy");
        var result = enforcer.ConvertNameDeterministic("CUSTOMER-DATA", NameKind.ClassName, TargetLanguage.CSharp);
        result.Should().Be("LegacyCustomerData");
    }

    [Fact]
    public void ConvertNameDeterministic_NonClassNameWithPrefix_DoesNotApplyPrefix()
    {
        var enforcer = CreateEnforcer(classNamePrefix: "Legacy");
        var result = enforcer.ConvertNameDeterministic("PROCESS-ORDER", NameKind.MethodName, TargetLanguage.CSharp);
        result.Should().Be("processOrder");
    }

    #endregion

    #region ConvertNameDeterministic - reserved words

    [Fact]
    public void ConvertNameDeterministic_CSharpReservedWord_AppliesAtPrefix()
    {
        var enforcer = CreateEnforcer();
        // "CLASS" in COBOL → "class" as method → reserved in C#
        var result = enforcer.ConvertNameDeterministic("CLASS", NameKind.MethodName, TargetLanguage.CSharp);
        result.Should().Be("@class");
    }

    [Fact]
    public void ConvertNameDeterministic_JavaReservedWord_AppendsUnderscore()
    {
        var enforcer = CreateEnforcer();
        var result = enforcer.ConvertNameDeterministic("CLASS", NameKind.MethodName, TargetLanguage.Java);
        result.Should().Be("class_");
    }

    [Fact]
    public void ConvertNameDeterministic_NonReservedWord_NoEscape()
    {
        var enforcer = CreateEnforcer();
        var result = enforcer.ConvertNameDeterministic("PROCESS-ORDER", NameKind.MethodName, TargetLanguage.CSharp);
        result.Should().NotStartWith("@");
        result.Should().NotEndWith("_");
    }

    #endregion

    #region ValidateName

    [Theory]
    [InlineData("CustomerData", NameKind.ClassName, true)]
    [InlineData("customerData", NameKind.ClassName, false)]
    [InlineData("Customer123", NameKind.ClassName, true)]
    [InlineData("123Customer", NameKind.ClassName, false)]
    public void ValidateName_ClassName_ValidatesCorrectly(string name, NameKind kind, bool expected)
    {
        var enforcer = CreateEnforcer();
        enforcer.ValidateName(name, kind).Should().Be(expected);
    }

    [Theory]
    [InlineData("processOrder", NameKind.MethodName, true)]
    [InlineData("ProcessOrder", NameKind.MethodName, false)]
    [InlineData("process123", NameKind.MethodName, true)]
    public void ValidateName_MethodName_ValidatesCorrectly(string name, NameKind kind, bool expected)
    {
        var enforcer = CreateEnforcer();
        enforcer.ValidateName(name, kind).Should().Be(expected);
    }

    [Theory]
    [InlineData("MAX_RETRIES", NameKind.ConstantName, true)]
    [InlineData("maxRetries", NameKind.ConstantName, false)]
    [InlineData("MAX_123", NameKind.ConstantName, true)]
    public void ValidateName_ConstantName_ValidatesCorrectly(string name, NameKind kind, bool expected)
    {
        var enforcer = CreateEnforcer();
        enforcer.ValidateName(name, kind).Should().Be(expected);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void ValidateName_EmptyOrWhitespace_ReturnsFalse(string name)
    {
        var enforcer = CreateEnforcer();
        enforcer.ValidateName(name, NameKind.MethodName).Should().BeFalse();
    }

    [Fact]
    public void ValidateName_UnknownNameKind_ReturnsTrue()
    {
        var enforcer = CreateEnforcer();
        // Default case in switch returns true
        enforcer.ValidateName("anyName", (NameKind)99).Should().BeTrue();
    }

    #endregion

    #region SuggestCorrectedName

    [Fact]
    public void SuggestCorrectedName_InvalidName_ReturnsConvertedName()
    {
        var enforcer = CreateEnforcer();
        // SuggestCorrectedName delegates to ConvertNameDeterministic
        var result = enforcer.SuggestCorrectedName("VALIDATE-CUSTOMER", NameKind.MethodName, TargetLanguage.CSharp);
        result.Should().Be("validateCustomer");
    }

    [Fact]
    public void SuggestCorrectedName_ClassName_ReturnsPascalCase()
    {
        var enforcer = CreateEnforcer();
        var result = enforcer.SuggestCorrectedName("PROCESS-PAYMENT", NameKind.ClassName, TargetLanguage.Java);
        result.Should().Be("ProcessPayment");
    }

    #endregion
}
