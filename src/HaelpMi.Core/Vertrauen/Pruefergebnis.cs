using System.Diagnostics.CodeAnalysis;

namespace HaelpMi.Core.Vertrauen;

/// <summary>Entweder ein geprüfter Wert oder ein Ablehnungsgrund, nie beides.</summary>
public sealed class Pruefergebnis<T> where T : class
{
    private Pruefergebnis(T? wert, Ablehnungsgrund? grund)
    {
        Wert = wert;
        Grund = grund;
    }

    public T? Wert { get; }

    public Ablehnungsgrund? Grund { get; }

    [MemberNotNullWhen(true, nameof(Wert))]
    [MemberNotNullWhen(false, nameof(Grund))]
    public bool Gueltig => Wert is not null;

    public static implicit operator Pruefergebnis<T>(T wert) => new(wert, null);

    public static implicit operator Pruefergebnis<T>(Ablehnungsgrund grund) => new(null, grund);
}
