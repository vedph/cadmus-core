using Microsoft.Extensions.Logging;
using Spectre.Console;
using System;

namespace Cadmus.Cli.Services;

/// <summary>
/// A logger which forwards everything to another logger, and also shows in
/// the console those messages which the user should not miss, i.e. warnings
/// and errors.
/// </summary>
/// <param name="logger">The target logger.</param>
internal sealed class ConsoleWarningLogger(ILogger logger) : ILogger
{
    private readonly ILogger _logger = logger
        ?? throw new ArgumentNullException(nameof(logger));

    /// <summary>
    /// Begins a logical operation scope.
    /// </summary>
    /// <typeparam name="TState">The type of the state.</typeparam>
    /// <param name="state">The state.</param>
    /// <returns>Scope or null.</returns>
    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => _logger.BeginScope(state);

    /// <summary>
    /// Checks if the given log level is enabled.
    /// </summary>
    /// <param name="logLevel">The level.</param>
    /// <returns>True if enabled.</returns>
    public bool IsEnabled(LogLevel logLevel) =>
        IsShown(logLevel) || _logger.IsEnabled(logLevel);

    private static bool IsShown(LogLevel logLevel) =>
        logLevel is >= LogLevel.Warning and < LogLevel.None;

    /// <summary>
    /// Writes a log entry.
    /// </summary>
    /// <typeparam name="TState">The type of the state.</typeparam>
    /// <param name="logLevel">The level.</param>
    /// <param name="eventId">The event ID.</param>
    /// <param name="state">The entry to write.</param>
    /// <param name="exception">The related exception if any.</param>
    /// <param name="formatter">The function building the message.</param>
    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state,
        Exception? exception, Func<TState, Exception?, string> formatter)
    {
        ArgumentNullException.ThrowIfNull(formatter);

        _logger.Log(logLevel, eventId, state, exception, formatter);

        if (IsShown(logLevel))
        {
            string color = logLevel == LogLevel.Warning ? "yellow" : "red";
            AnsiConsole.MarkupLine($"[{color}]{logLevel}: " +
                Markup.Escape(formatter(state, exception)) + "[/]");
        }
    }
}
