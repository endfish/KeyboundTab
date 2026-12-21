using FFXIVClientStructs.FFXIV.Component.GUI;

namespace KeyboundTab.Native;

internal static unsafe class RuntimeCompatibility
{
    // Dalamud resolves these functions for the loaded executable. Patches can
    // relocate them even when the input behavior and layouts stay the same.
    public static bool HasInputFunctions() =>
        ReadableMemory.IsExecutable((nint)AtkTextInput.MemberFunctionPointers.ProcessKeyShortcut)
        && ReadableMemory.IsExecutable((nint)AtkComponentTextInput.MemberFunctionPointers.InsertText);

    public static string ReadGameVersion()
    {
        var executable = Environment.ProcessPath;
        if (executable == null)
            return "unknown";
        var path = Path.Combine(Path.GetDirectoryName(executable)!, "ffxivgame.ver");
        try
        {
            return File.ReadAllText(path).Trim();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return "unknown";
        }
    }
}
