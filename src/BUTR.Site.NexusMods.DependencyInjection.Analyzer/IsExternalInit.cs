// Polyfill: records/init-only setters require this type, which netstandard2.0 does not provide.
namespace System.Runtime.CompilerServices;

internal static class IsExternalInit;