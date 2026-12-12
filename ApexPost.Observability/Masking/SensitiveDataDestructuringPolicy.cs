using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Serilog.Core;
using Serilog.Events;

namespace ApexPost.Observability.Masking;

/// <summary>
/// Destructuring policy for objects logged with @ (for example <c>{@Request}</c>). When a type has a property with a sensitive
/// name (Password, AccessToken, ApiKey, RecipientPhone, ...), that property is written as *** and its getter is never called,
/// so the secret never enters the logging pipeline. Types without such a property use Serilog's normal destructuring.
/// </summary>
public sealed class SensitiveDataDestructuringPolicy : IDestructuringPolicy
{
    private static readonly ConcurrentDictionary<Type, PropertyInfo[]?> PropertiesByType = new();

    public bool TryDestructure(
        object value, ILogEventPropertyValueFactory propertyValueFactory, [NotNullWhen(true)] out LogEventPropertyValue? result)
    {
        var type = value.GetType();
        var properties = PropertiesByType.GetOrAdd(type, PropertiesWhenAnyIsSensitive);
        if (properties is null)
        {
            result = null;
            return false;
        }

        var logProperties = new List<LogEventProperty>(properties.Length);
        foreach (var property in properties)
        {
            var logValue = SensitiveData.IsSensitiveName(property.Name)
                ? new ScalarValue(SensitiveData.Mask)
                : propertyValueFactory.CreatePropertyValue(ReadSafely(property, value), destructureObjects: true);
            logProperties.Add(new LogEventProperty(property.Name, logValue));
        }

        result = new StructureValue(logProperties, type.Name);
        return true;
    }

    /// <summary>All readable public properties of the type when at least one of them is sensitive; otherwise null.</summary>
    private static PropertyInfo[]? PropertiesWhenAnyIsSensitive(Type type)
    {
        if (type.IsPrimitive || type.IsEnum || type == typeof(string) || type.Namespace?.StartsWith("System", StringComparison.Ordinal) == true)
            return null;

        var properties = type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(property => property.CanRead && property.GetIndexParameters().Length == 0)
            .ToArray();

        return properties.Any(property => SensitiveData.IsSensitiveName(property.Name)) ? properties : null;
    }

    private static object? ReadSafely(PropertyInfo property, object owner)
    {
        try
        {
            return property.GetValue(owner);
        }
        catch (TargetInvocationException exception)
        {
            // A getter that throws must not break logging.
            return $"<{exception.InnerException?.GetType().Name ?? "error"}>";
        }
    }
}
