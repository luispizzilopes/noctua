namespace ExtendFile.Noctua.Domain.Modules.Automation.Enums;

/// <summary>Métodos aceitos pela etapa HTTP (RN-H02).</summary>
public enum HttpVerb
{
    Get = 1,
    Post = 2,
    Put = 3,
    Patch = 4,
    Delete = 5
}

/// <summary>Formato do body da etapa HTTP (RN-H02).</summary>
public enum HttpBodyKind
{
    Json = 1,
    Text = 2,

    /// <summary><c>application/x-www-form-urlencoded</c>: os pares ficam em <c>Form</c>.</summary>
    Form = 3
}
