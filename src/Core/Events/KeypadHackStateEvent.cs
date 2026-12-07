namespace ShadowHeist.Core.Events;

/// <summary>
/// Published when a keypad terminal starts, stops, or completes its hack sequence.
/// </summary>
public readonly record struct KeypadHackStateEvent(string TerminalId, bool IsHacking, bool IsCompleted);
