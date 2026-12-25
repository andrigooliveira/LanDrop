global using static LanDrop.Setup.Texts;

namespace LanDrop.Setup;

public static class Texts
{
    /// <summary>So preenche os espacos. Fica com este nome para uma traducao entrar aqui um dia, como no MacBar.</summary>
    public static string Tr(string text, params object[] values) => values.Length == 0 ? text : string.Format(text, values);
}
