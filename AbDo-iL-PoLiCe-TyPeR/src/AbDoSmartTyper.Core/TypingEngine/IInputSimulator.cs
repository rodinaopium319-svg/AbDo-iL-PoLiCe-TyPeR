namespace AbDoSmartTyper.Core.TypingEngine;

public interface IInputSimulator
{
    int CurrentSpeedMs { get; set; }

    Task DeleteBackwardsAsync(int count, CancellationToken cancellationToken = default);

    Task TypeTextAsync(string text, CancellationToken cancellationToken = default);

    Task ReplaceTextAsync(int charsToDelete, string replacementText, CancellationToken cancellationToken = default);
}
