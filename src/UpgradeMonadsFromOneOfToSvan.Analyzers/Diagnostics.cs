using Microsoft.CodeAnalysis;

namespace UpgradeMonadsFromOneOfToSvan.Analyzers;

internal static class Diagnostics
{
    public const string Category = "Upgrade";

    public static readonly DiagnosticDescriptor UsingOneOfMonads = new(
        id: "UMSV001",
        title: "OneOf.Monads usage detected",
        messageFormat: "Using OneOf.Monads detected; migrate to Svan.Monads v2.x",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Info,
        isEnabledByDefault: true,
        description: "Svan.Monads v2.x removed the OneOf dependency and changed public APIs (Match/Switch -> Fold/Do...).");

    public static readonly DiagnosticDescriptor MatchOrSwitchUsage = new(
        id: "UMSV002",
        title: "Match/Switch usage detected",
        messageFormat: "{0} uses {1}; Svan.Monads v2.x uses Fold/Do APIs",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor WrapperConstruction = new(
        id: "UMSV003",
        title: "OneOf wrapper type construction detected",
        messageFormat: "Constructing {0}; wrapper types were removed in Svan.Monads v2.x",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor ImplicitConversion = new(
        id: "UMSV004",
        title: "Implicit conversion no longer available",
        messageFormat: "Implicit conversion to {0} is not available in Svan.Monads v2.x",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true);
}
