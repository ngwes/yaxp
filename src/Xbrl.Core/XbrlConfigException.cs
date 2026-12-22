namespace Xbrl.Core;

public sealed class XbrlConfigException(string message, Exception? inner = null) : Exception(message, inner);
