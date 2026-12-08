#if !NET5_0_OR_GREATER
// The compiler needs this type for init-only setters and records; .NET 5 and later have it.
namespace System.Runtime.CompilerServices;

internal static class IsExternalInit
{
}
#endif
