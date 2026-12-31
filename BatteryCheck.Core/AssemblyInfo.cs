using System.Runtime.InteropServices;

// Static imports in Core are Windows APIs. OpenVR uses its own verified absolute path.
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
