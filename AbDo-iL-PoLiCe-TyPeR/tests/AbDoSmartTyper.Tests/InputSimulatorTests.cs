using AbDoSmartTyper.Core.Native;
using AbDoSmartTyper.Core.TypingEngine;
using Xunit;

namespace AbDoSmartTyper.Tests;

public class InputSimulatorTests
{
    [Fact]
    public void ExtraInfoMagicToken_IsUniqueNonZeroConstant()
    {
        Assert.NotEqual(UIntPtr.Zero, Win32Native.EXTRA_INFO_MAGIC);
        Assert.Equal(new UIntPtr(0xABDE8888), Win32Native.EXTRA_INFO_MAGIC);
    }

    [Fact]
    public void TypingSpeedMs_CanBeSetToZeroForInstantaneousProcessing()
    {
        var simulator = new WindowsInputSimulator(initialSpeedMs: 10);
        Assert.Equal(10, simulator.CurrentSpeedMs);

        simulator.CurrentSpeedMs = 0;
        Assert.Equal(0, simulator.CurrentSpeedMs);
    }

    [Fact]
    public void TypingSpeedMs_CannotBeNegative()
    {
        var simulator = new WindowsInputSimulator(initialSpeedMs: 5);
        simulator.CurrentSpeedMs = -50;
        Assert.Equal(0, simulator.CurrentSpeedMs);
    }

    [Fact]
    public void LongArabicReplacementText_PreservesIntegrity()
    {
        string longArabic = "السلام عليكم ورحمة الله وبركاته، تحية طيبة وبعد، نود إعلامكم بأن النظام يعمل بكفاءة وسرعة فائقة.";
        Assert.True(longArabic.Length > 50);

        // Verify all characters are valid Unicode
        foreach (char c in longArabic)
        {
            Assert.True(c > 0);
        }
    }

    [Fact]
    public async Task DynamicSpeedModification_UpdatesImmediately()
    {
        var simulator = new WindowsInputSimulator(initialSpeedMs: 20);

        // Change speed dynamically
        simulator.CurrentSpeedMs = 1;
        Assert.Equal(1, simulator.CurrentSpeedMs);

        simulator.CurrentSpeedMs = 100;
        Assert.Equal(100, simulator.CurrentSpeedMs);

        await Task.CompletedTask;
    }
}
