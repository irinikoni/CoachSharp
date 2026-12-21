using CoachSharp.Core.Win32;
using Xunit;

namespace CoachSharp.Core.Tests;

public sealed class HotkeyParserTests
{
    [Theory]
    [InlineData("Ctrl+Alt+O", 0x0002u | 0x0001u, (uint)'O')]
    [InlineData("Ctrl+Shift+F9", 0x0002u | 0x0004u, 0x78u)]
    [InlineData("Control+Win+A", 0x0002u | 0x0008u, (uint)'A')]
    [InlineData("ctrl + alt + o", 0x0002u | 0x0001u, (uint)'O')]
    [InlineData("Alt+0", 0x0001u, (uint)'0')]
    [InlineData("Win+9", 0x0008u, (uint)'9')]
    [InlineData("Shift+F1", 0x0004u, 0x70u)]
    [InlineData("Alt+F12", 0x0001u, 0x7Bu)]
    [InlineData("Ctrl+Alt+Shift+Win+Z", 0x0002u | 0x0001u | 0x0004u | 0x0008u, (uint)'Z')]
    public void TryParse_ValidHotkey_ReturnsExpectedModsAndVk(string text, uint expectedMods, uint expectedVk)
    {
        bool ok = HotkeyParser.TryParse(text, out uint mods, out uint vk);

        Assert.True(ok);
        Assert.Equal(expectedMods, mods);
        Assert.Equal(expectedVk, vk);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Foo")]
    [InlineData("O")]
    [InlineData("F9")]
    [InlineData("Ctrl")]
    [InlineData("Ctrl+Alt")]
    [InlineData("Ctrl+")]
    [InlineData("+O")]
    [InlineData("Ctrl++O")]
    [InlineData("Ctrl+F0")]
    [InlineData("Ctrl+F13")]
    [InlineData("Ctrl+F01")]
    [InlineData("Ctrl+Space")]
    [InlineData("Super+O")]
    [InlineData("Ctrl+Ctrl+O")]
    [InlineData("Ctrl+Control+O")]
    [InlineData("Ctrl+A+B")]
    public void TryParse_InvalidHotkey_ReturnsFalseAndZerosOutputs(string? text)
    {
        bool ok = HotkeyParser.TryParse(text, out uint mods, out uint vk);

        Assert.False(ok);
        Assert.Equal(0u, mods);
        Assert.Equal(0u, vk);
    }
}
