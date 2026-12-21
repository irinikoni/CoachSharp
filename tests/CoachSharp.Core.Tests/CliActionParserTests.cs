using CoachSharp.Core.Suite;
using Xunit;

namespace CoachSharp.Core.Tests;

public sealed class CliActionParserTests
{
    private const long FixedNow = 1796000000;

    [Fact]
    public void Parse_OpenMatch_ReturnsOpenMatchAction()
    {
        var dto = CliActionParser.Parse(["--open-match", "abc"], FixedNow);

        Assert.NotNull(dto);
        Assert.Equal(SuiteProtocol.OpenMatchAction, dto!.Action);
        Assert.Equal("abc", dto.MatchId);
        Assert.Null(dto.DemoPath);
        Assert.Equal(FixedNow, dto.CreatedAtUtc);
    }

    [Fact]
    public void Parse_OpenMatchWithDemo_ReturnsCombinedAction()
    {
        var dto = CliActionParser.Parse(["--open-match", "match_7", "--demo", @"C:\Archive\match_7.dem"], FixedNow);

        Assert.NotNull(dto);
        Assert.Equal(SuiteProtocol.OpenMatchAction, dto!.Action);
        Assert.Equal("match_7", dto.MatchId);
        Assert.Equal(@"C:\Archive\match_7.dem", dto.DemoPath);
        Assert.Equal(FixedNow, dto.CreatedAtUtc);
    }

    [Fact]
    public void Parse_DemoFlag_ReturnsOpenMatchActionWithDemoPath()
    {
        var dto = CliActionParser.Parse(["--demo", @"C:\x\y.dem"], FixedNow);

        Assert.NotNull(dto);
        Assert.Equal(SuiteProtocol.OpenMatchAction, dto!.Action);
        Assert.Null(dto.MatchId);
        Assert.Equal(@"C:\x\y.dem", dto.DemoPath);
        Assert.Equal(FixedNow, dto.CreatedAtUtc);
    }

    [Fact]
    public void Parse_BareDemPath_ReturnsOpenMatchActionWithDemoPath()
    {
        var dto = CliActionParser.Parse([@"C:\x\y.dem"], FixedNow);

        Assert.NotNull(dto);
        Assert.Equal(SuiteProtocol.OpenMatchAction, dto!.Action);
        Assert.Null(dto.MatchId);
        Assert.Equal(@"C:\x\y.dem", dto.DemoPath);
        Assert.Equal(FixedNow, dto.CreatedAtUtc);
    }

    [Fact]
    public void Parse_RenderDeath_ReturnsRenderDeathAction()
    {
        var dto = CliActionParser.Parse(
            ["--render-death", "--match", "abc", "--steamid", "76561198000000001", "--round", "7", "--tick", "12345"],
            FixedNow);

        Assert.NotNull(dto);
        Assert.Equal(SuiteProtocol.RenderDeathClipAction, dto!.Action);
        Assert.Equal("abc", dto.MatchId);
        Assert.Equal("76561198000000001", dto.SteamId64);
        Assert.Equal(7, dto.Round);
        Assert.Equal(12345, dto.Tick);
        Assert.Equal(FixedNow, dto.CreatedAtUtc);
    }

    [Fact]
    public void Parse_RenderDeathFlagsOutOfOrderWithDemo_ReturnsAction()
    {
        var dto = CliActionParser.Parse(
            ["--render-death", "--tick", "500", "--round", "12", "--demo", @"C:\Archive\m.dem", "--steamid", "76561198000000001", "--match", "m1"],
            FixedNow);

        Assert.NotNull(dto);
        Assert.Equal(SuiteProtocol.RenderDeathClipAction, dto!.Action);
        Assert.Equal("m1", dto.MatchId);
        Assert.Equal("76561198000000001", dto.SteamId64);
        Assert.Equal(@"C:\Archive\m.dem", dto.DemoPath);
        Assert.Equal(12, dto.Round);
        Assert.Equal(500, dto.Tick);
    }

    public static TheoryData<string[]> InvalidArgs => new()
    {
        Array.Empty<string>(),
        new[] { "--background" },
        new[] { "--open-match" },
        new[] { "--open-match", "" },
        new[] { "--open-match", "   " },
        new[] { "--open-match", "--demo" },
        new[] { "--open-match", "abc", "--unknown", "1" },
        new[] { "--open-match", "a/b" },
        new[] { "--open-match", "a\"b" },
        new[] { "--demo" },
        new[] { "--demo", @"C:\x\y.exe" },
        new[] { "--demo", @"C:\x\..\evil.dem" },
        new[] { @"C:\x\y.exe" },
        new[] { @"C:\x\..\y.dem" },
        new[] { @"relative.dem" },
        new[] { "--render-death" },
        new[] { "--render-death", "--match", "abc", "--steamid", "76561198000000001", "--round", "7" },
        new[] { "--render-death", "--match", "abc", "--steamid", "76561198000000001", "--tick", "100" },
        new[] { "--render-death", "--match", "abc", "--round", "7", "--tick", "100" },
        new[] { "--render-death", "--steamid", "76561198000000001", "--round", "7", "--tick", "100" },
        new[] { "--render-death", "--match", "abc", "--steamid", "not-a-sid", "--round", "7", "--tick", "100" },
        new[] { "--render-death", "--match", "abc", "--steamid", "0", "--round", "7", "--tick", "100" },
        new[] { "--render-death", "--match", "abc", "--steamid", "76561198000000001", "--round", "-1", "--tick", "100" },
        new[] { "--render-death", "--match", "abc", "--steamid", "76561198000000001", "--round", "7", "--tick", "-1" },
        new[] { "--render-death", "--match", "abc", "--steamid", "76561198000000001", "--round", "7", "--tick", "abc" },
        new[] { "--render-death", "--match", "abc", "--match", "def", "--steamid", "76561198000000001", "--round", "7", "--tick", "100" },
        new[] { "--render-death", "--match", "abc", "--steamid", "76561198000000001", "--round", "7", "--tick", "100", "--extra" },
    };

    [Theory]
    [MemberData(nameof(InvalidArgs))]
    public void Parse_InvalidOrMissingFlags_ReturnsNull(string[] args)
    {
        Assert.Null(CliActionParser.Parse(args, FixedNow));
    }

    [Fact]
    public void Parse_NullArgs_ReturnsNull()
    {
        Assert.Null(CliActionParser.Parse(null, FixedNow));
    }
}
