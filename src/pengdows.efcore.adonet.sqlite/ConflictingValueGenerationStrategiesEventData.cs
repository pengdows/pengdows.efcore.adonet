using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Microsoft.EntityFrameworkCore.Diagnostics;

/// <summary>Diagnostic payload for a SQLite identity strategy that conflicts with another generation strategy.</summary>
public sealed class ConflictingValueGenerationStrategiesEventData : EventData
{
    public ConflictingValueGenerationStrategiesEventData(
        EventDefinitionBase eventDefinition,
        Func<EventDefinitionBase, EventData, string> messageGenerator,
        SqliteValueGenerationStrategy sqliteValueGenerationStrategy,
        string otherValueGenerationStrategy,
        IReadOnlyProperty property)
        : base(eventDefinition, messageGenerator)
    {
        SqliteValueGenerationStrategy = sqliteValueGenerationStrategy;
        OtherValueGenerationStrategy = otherValueGenerationStrategy;
        Property = property;
    }

    public SqliteValueGenerationStrategy SqliteValueGenerationStrategy { get; }

    public string OtherValueGenerationStrategy { get; }

    public IReadOnlyProperty Property { get; }
}
