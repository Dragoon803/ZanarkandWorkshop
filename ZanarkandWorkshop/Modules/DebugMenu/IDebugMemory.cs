using FFXProjectEditor.Services;

namespace FFXProjectEditor.Modules.DebugMenu;

// Keeps the debug write path testable without connecting to a running game.
internal interface IDebugMemory
{
    T Read<T>(int address, bool relative = true);
    T[] Read<T>(int address, int count, bool relative = true);
    void Write<T>(int address, T value, bool relative = true);
    void Write(int address, byte[] value, bool relative = true);
}

internal sealed class DebugProcessMemory : IDebugMemory
{
    public T Read<T>(int address, bool relative = true) => MemSharp_Service.Instance.Read<T>(address, relative);
    public T[] Read<T>(int address, int count, bool relative = true) => MemSharp_Service.Instance.Read<T>(address, count, relative);
    public void Write<T>(int address, T value, bool relative = true) => MemSharp_Service.Instance.Write(address, value, relative);
    public void Write(int address, byte[] value, bool relative = true) => MemSharp_Service.Instance.Write(address, value, relative);
}
