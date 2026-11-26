using AbDoSmartTyper.Core.KeyboardEngine;
using AbDoSmartTyper.Core.Models;
using AbDoSmartTyper.Core.Native;
using Xunit;

namespace AbDoSmartTyper.Tests;

public class ShortcutDetectorTests
{
    private static ShortcutDetector CreateDetector(params ShortcutItem[] shortcuts)
    {
        var settings = new AppSettings
        {
            ActivationKey = TriggerActivationKey.Space,
            MaxBufferSize = 64,
            CaseSensitive = true
        };

        var detector = new ShortcutDetector(settings);
        detector.SetShortcuts(shortcuts);
        return detector;
    }

    [Fact]
    public void ArabicSingleCharacterShortcut_ExpandsOnSpace()
    {
        // س -> السلام عليكم ورحمة الله وبركاته
        var arabicShortcut = new ShortcutItem
        {
            Trigger = "س",
            Replacement = "السلام عليكم ورحمة الله وبركاته",
            IsEnabled = true
        };

        var detector = CreateDetector(arabicShortcut);

        ShortcutMatchedEventArgs? matched = null;
        detector.ShortcutMatched += (_, e) => matched = e;

        // Simulate typing 'س' followed by Space
        detector.ProcessKeyEvent(0, 'س');
        detector.ProcessKeyEvent(Win32Native.VK_SPACE, ' ');

        Assert.NotNull(matched);
        Assert.Equal("س", matched.Shortcut.Trigger);
        Assert.Equal("السلام عليكم ورحمة الله وبركاته", matched.Shortcut.Replacement);
        // Chars to delete: 1 ('س') + 1 (Space) = 2
        Assert.Equal(2, matched.CharsToDelete);
    }

    [Fact]
    public void LongestMatchPriority_PrefersAbcOverAb()
    {
        // Requirement 4: Shortcut 1: ab, Shortcut 2: abc. User types abc + Space -> selects abc, not ab.
        var shortSc = new ShortcutItem { Trigger = "ab", Replacement = "Short AB", IsEnabled = true };
        var longSc = new ShortcutItem { Trigger = "abc", Replacement = "Long ABC", IsEnabled = true };

        // Register in arbitrary order
        var detector = CreateDetector(shortSc, longSc);

        ShortcutMatchedEventArgs? matched = null;
        detector.ShortcutMatched += (_, e) => matched = e;

        detector.ProcessKeyEvent(0, 'a');
        detector.ProcessKeyEvent(0, 'b');
        detector.ProcessKeyEvent(0, 'c');
        detector.ProcessKeyEvent(Win32Native.VK_SPACE, ' ');

        Assert.NotNull(matched);
        Assert.Equal("abc", matched.Shortcut.Trigger);
        Assert.Equal("Long ABC", matched.Shortcut.Replacement);
        Assert.Equal(4, matched.CharsToDelete); // 3 chars + 1 space
    }

    [Fact]
    public void WordBoundary_RejectsTriggerInsideUnrelatedWord()
    {
        // Shortcut: ab. User types "crab " -> should NOT trigger because 'c' immediately precedes 'ab'
        var shortcut = new ShortcutItem { Trigger = "ab", Replacement = "Expanded AB", IsEnabled = true };
        var detector = CreateDetector(shortcut);

        bool triggered = false;
        detector.ShortcutMatched += (_, _) => triggered = true;

        foreach (char c in "crab ")
        {
            detector.ProcessKeyEvent(c == ' ' ? Win32Native.VK_SPACE : 0u, c);
        }

        Assert.False(triggered, "Shortcut should not trigger when embedded in the middle of a word.");
    }

    [Fact]
    public void WordBoundary_AcceptsTriggerAfterWhitespaceOrPunctuation()
    {
        // Shortcut: ab. User types "hello ab " -> SHOULD trigger because 'ab' is preceded by a space
        var shortcut = new ShortcutItem { Trigger = "ab", Replacement = "Expanded AB", IsEnabled = true };
        var detector = CreateDetector(shortcut);

        ShortcutMatchedEventArgs? matched = null;
        detector.ShortcutMatched += (_, e) => matched = e;

        foreach (char c in "hello ab ")
        {
            detector.ProcessKeyEvent(c == ' ' ? Win32Native.VK_SPACE : 0u, c);
        }

        Assert.NotNull(matched);
        Assert.Equal("ab", matched.Shortcut.Trigger);
    }

    [Fact]
    public void EnglishMultiCharacterShortcut_ExpandsOnSpace()
    {
        var shortcut = new ShortcutItem
        {
            Trigger = "brb",
            Replacement = "Be right back!",
            IsEnabled = true
        };

        var detector = CreateDetector(shortcut);
        ShortcutMatchedEventArgs? matched = null;
        detector.ShortcutMatched += (_, e) => matched = e;

        detector.ProcessKeyEvent(0, 'b');
        detector.ProcessKeyEvent(0, 'r');
        detector.ProcessKeyEvent(0, 'b');
        detector.ProcessKeyEvent(Win32Native.VK_SPACE, ' ');

        Assert.NotNull(matched);
        Assert.Equal("brb", matched.Shortcut.Trigger);
        Assert.Equal(4, matched.CharsToDelete); // 3 chars + 1 space
    }

    [Fact]
    public void BackspaceKey_CorrectlyModifiesKeystrokeBuffer()
    {
        var shortcut = new ShortcutItem
        {
            Trigger = "ty",
            Replacement = "Thank you",
            IsEnabled = true
        };

        var detector = CreateDetector(shortcut);
        ShortcutMatchedEventArgs? matched = null;
        detector.ShortcutMatched += (_, e) => matched = e;

        // User typed 't', then accidentally 'x', then backspace, then 'y'
        detector.ProcessKeyEvent(0, 't');
        detector.ProcessKeyEvent(0, 'x');
        detector.ProcessKeyEvent(Win32Native.VK_BACK, null);
        detector.ProcessKeyEvent(0, 'y');
        detector.ProcessKeyEvent(Win32Native.VK_SPACE, ' ');

        Assert.NotNull(matched);
        Assert.Equal("ty", matched.Shortcut.Trigger);
    }

    [Fact]
    public void DisabledShortcut_DoesNotTrigger()
    {
        var shortcut = new ShortcutItem
        {
            Trigger = "test",
            Replacement = "Replacement text",
            IsEnabled = false
        };

        var detector = CreateDetector(shortcut);
        bool triggered = false;
        detector.ShortcutMatched += (_, _) => triggered = true;

        foreach (char c in "test ")
        {
            detector.ProcessKeyEvent(c == ' ' ? Win32Native.VK_SPACE : 0u, c);
        }

        Assert.False(triggered);
    }

    [Fact]
    public void InstantActivationKey_TriggersImmediatelyWithoutSpace()
    {
        var shortcut = new ShortcutItem
        {
            Trigger = "instant",
            Replacement = "Fast expansion",
            IsEnabled = true
        };

        var settings = new AppSettings
        {
            ActivationKey = TriggerActivationKey.Instant
        };

        var detector = new ShortcutDetector(settings);
        detector.SetShortcuts([shortcut]);

        ShortcutMatchedEventArgs? matched = null;
        detector.ShortcutMatched += (_, e) => matched = e;

        foreach (char c in "instant")
        {
            detector.ProcessKeyEvent(0, c);
        }

        Assert.NotNull(matched);
        Assert.Equal(7, matched.CharsToDelete); // No space delimiter
    }
}
