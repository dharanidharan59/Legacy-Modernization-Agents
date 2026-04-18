using Xunit;
using FluentAssertions;
using CobolToQuarkusMigration.Helpers;

namespace CobolToQuarkusMigration.Tests.Helpers;

public class TokenHelperTests
{
    #region EstimateTokens

    [Fact]
    public void EstimateTokens_EmptyString_ReturnsZero()
    {
        TokenHelper.EstimateTokens(string.Empty).Should().Be(0);
    }

    [Fact]
    public void EstimateTokens_NullString_ReturnsZero()
    {
        TokenHelper.EstimateTokens(null!).Should().Be(0);
    }

    [Fact]
    public void EstimateTokens_ReturnsPositiveCount()
    {
        // 35 chars / 3.5 chars-per-token = 10 tokens
        var text = new string('a', 35);
        TokenHelper.EstimateTokens(text).Should().Be(10);
    }

    [Fact]
    public void EstimateTokens_CeilsResult()
    {
        // 8 chars / 3.5 = 2.28... → ceiling → 3
        var text = new string('a', 8);
        TokenHelper.EstimateTokens(text).Should().Be(3);
    }

    #endregion

    #region EstimateCobolTokens

    [Fact]
    public void EstimateCobolTokens_EmptyString_ReturnsZero()
    {
        TokenHelper.EstimateCobolTokens(string.Empty).Should().Be(0);
    }

    [Fact]
    public void EstimateCobolTokens_NullString_ReturnsZero()
    {
        TokenHelper.EstimateCobolTokens(null!).Should().Be(0);
    }

    [Fact]
    public void EstimateCobolTokens_UsesThreeCharsPerToken()
    {
        // 30 chars / 3.0 = 10 tokens
        var text = new string('X', 30);
        TokenHelper.EstimateCobolTokens(text).Should().Be(10);
    }

    [Fact]
    public void EstimateCobolTokens_CeilsResult()
    {
        // 7 chars / 3.0 = 2.33... → ceiling → 3
        var text = new string('X', 7);
        TokenHelper.EstimateCobolTokens(text).Should().Be(3);
    }

    #endregion

    #region TruncateToTokenLimit

    [Fact]
    public void TruncateToTokenLimit_EmptyContent_ReturnsUnchangedNotTruncated()
    {
        var (content, wasTruncated) = TokenHelper.TruncateToTokenLimit(string.Empty, 100);
        wasTruncated.Should().BeFalse();
        content.Should().BeEmpty();
    }

    [Fact]
    public void TruncateToTokenLimit_ContentWithinLimit_ReturnsSameNotTruncated()
    {
        var shortContent = "hello world"; // ~4 tokens
        var (content, wasTruncated) = TokenHelper.TruncateToTokenLimit(shortContent, 100);
        wasTruncated.Should().BeFalse();
        content.Should().Be(shortContent);
    }

    [Fact]
    public void TruncateToTokenLimit_ContentExceedsLimit_ReturnsTruncatedFlag()
    {
        // 10_000 chars → ~2857 tokens; limit to 10 tokens
        var largeContent = new string('a', 10_000);
        var (content, wasTruncated) = TokenHelper.TruncateToTokenLimit(largeContent, 10);
        wasTruncated.Should().BeTrue();
        content.Should().Contain("TRUNCATED");
    }

    [Fact]
    public void TruncateToTokenLimit_PreserveStart_KeepsBeginning()
    {
        var largeContent = "START" + new string('x', 10_000);
        var (content, _) = TokenHelper.TruncateToTokenLimit(largeContent, 10, preserveStart: true);
        content.Should().StartWith("START");
    }

    [Fact]
    public void TruncateToTokenLimit_PreserveEnd_KeepsEnding()
    {
        var largeContent = new string('x', 10_000) + "\nEND";
        var (content, _) = TokenHelper.TruncateToTokenLimit(largeContent, 10, preserveStart: false);
        content.Should().Contain("END");
        content.Should().StartWith("[TRUNCATED");
    }

    #endregion

    #region TruncateCobolIntelligently

    [Fact]
    public void TruncateCobolIntelligently_EmptyContent_ReturnsEmpty()
    {
        var (content, wasTruncated, summary) = TokenHelper.TruncateCobolIntelligently(string.Empty, 100);
        wasTruncated.Should().BeFalse();
        content.Should().BeEmpty();
        summary.Should().Be("Empty content");
    }

    [Fact]
    public void TruncateCobolIntelligently_ContentWithinLimit_ReturnsFullContent()
    {
        var shortCobol = "       IDENTIFICATION DIVISION.\n       PROGRAM-ID. TEST.\n";
        var (content, wasTruncated, _) = TokenHelper.TruncateCobolIntelligently(shortCobol, 10_000);
        wasTruncated.Should().BeFalse();
        content.Should().Be(shortCobol);
    }

    [Fact]
    public void TruncateCobolIntelligently_LargeContent_ReturnsTruncatedWithNotice()
    {
        // Generate large COBOL-like content
        var lines = Enumerable.Range(1, 500).Select(i => $"       MOVE {i} TO WS-COUNTER-{i}.");
        var largeCobol = string.Join("\n", lines);
        var (content, wasTruncated, summary) = TokenHelper.TruncateCobolIntelligently(largeCobol, 50);
        wasTruncated.Should().BeTrue();
        content.Should().Contain("TRUNCATED");
        summary.Should().NotBeNullOrEmpty();
    }

    #endregion

    #region CalculateRequestDelay

    [Fact]
    public void CalculateRequestDelay_NormalValues_ReturnsPositiveDelay()
    {
        var delay = TokenHelper.CalculateRequestDelay(300_000, 20_000, 10_000);
        delay.Should().BePositive();
    }

    [Fact]
    public void CalculateRequestDelay_RespectsMinDelay()
    {
        // With very large TPM limit, delay would be tiny - should be clamped to minDelay
        var delay = TokenHelper.CalculateRequestDelay(100_000_000, 1, 1, minDelayMs: 2000);
        delay.Should().BeGreaterThanOrEqualTo(500); // minimum floor is max(500, minDelayMs)
    }

    [Fact]
    public void CalculateRequestDelay_RespectsMaxDelay()
    {
        // With tiny TPM limit, delay would be huge - should be clamped to 120s
        var delay = TokenHelper.CalculateRequestDelay(1, 1_000_000, 1_000_000);
        delay.Should().Be(120_000);
    }

    [Fact]
    public void CalculateRequestDelay_ZeroSafeRequestsPerMinute_Returns60Seconds()
    {
        // tokensPerRequest > tokensPerMinuteLimit, safeRequestsPerMinute → 0
        var delay = TokenHelper.CalculateRequestDelay(0, 10_000, 10_000);
        delay.Should().Be(60_000);
    }

    #endregion

    #region GetRateLimitSummary

    [Fact]
    public void GetRateLimitSummary_ReturnsNonEmptyString()
    {
        var summary = TokenHelper.GetRateLimitSummary(300_000, 20_000, 10_000);
        summary.Should().NotBeNullOrEmpty();
        summary.Should().Contain("300,000");
        summary.Should().Contain("20,000");
        summary.Should().Contain("10,000");
    }

    #endregion
}
