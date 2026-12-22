namespace Yaxp.Core;

public sealed class YaxpConfigException(string message, Exception? inner = null) : Exception(message, inner);
