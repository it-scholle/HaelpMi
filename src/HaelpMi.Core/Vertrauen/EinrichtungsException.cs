namespace HaelpMi.Core.Vertrauen;

/// <summary>Schlüssel oder Ausweise ließen sich nicht einrichten. Die Meldung ist für Nutzer geschrieben und nennt den Lösungsweg.</summary>
public sealed class EinrichtungsException(string meldung, Exception? ursache = null) : Exception(meldung, ursache);
