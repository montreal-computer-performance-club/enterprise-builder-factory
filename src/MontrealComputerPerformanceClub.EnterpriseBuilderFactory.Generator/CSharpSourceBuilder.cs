using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;

namespace MontrealComputerPerformanceClub.EnterpriseBuilderFactory.Generator;

internal sealed class CSharpSourceBuilder(int capacity)
{
    private const int SpacesPerIndent = 4;

    private readonly StringBuilder _sb = new(capacity);
    private bool _atLineStart = true;

    public CSharpSourceBuilder()
        : this(capacity: 1024) { }

    public int IndentLevel { get; private set; }

    public int Length
    {
        get { return _sb.Length; }
    }

    public CSharpSourceBuilder Indent()
    {
        IndentLevel++;
        return this;
    }

    public CSharpSourceBuilder Unindent()
    {
        if (IndentLevel == 0)
        {
            throw new InvalidOperationException("Cannot unindent below level 0.");
        }

        IndentLevel--;
        return this;
    }

    public CSharpSourceBuilder OpenBrace()
    {
        if (!_atLineStart)
        {
            AppendLine();
        }

        AppendLine("{");
        IndentLevel++;
        return this;
    }

    public CSharpSourceBuilder CloseBrace(string? suffix = null)
    {
        if (!_atLineStart)
        {
            AppendLine();
        }

        Unindent();
        if (String.IsNullOrEmpty(suffix))
        {
            AppendLine("}");
        }
        else
        {
            Append('}');
            AppendLine(suffix);
        }

        return this;
    }

    public IndentScope EnterIndent()
    {
        Indent();
        return new IndentScope(this);
    }

    public BlockScope EnterBlock()
    {
        OpenBrace();
        return new BlockScope(this, closeSuffix: null);
    }

    public BlockScope EnterBlock(string header, string? closeSuffix = null)
    {
        AppendLine(header);
        OpenBrace();
        return new BlockScope(this, closeSuffix);
    }

    public BlockScope EnterBlock(
        [InterpolatedStringHandlerArgument("")] ref InterpolatedStringHandler header,
        string? closeSuffix = null
    )
    {
        _ = header;
        if (!_atLineStart)
        {
            _sb.AppendLine();
            _atLineStart = true;
        }

        OpenBrace();
        return new BlockScope(this, closeSuffix);
    }

    public CSharpSourceBuilder Append(string? value)
    {
        if (!String.IsNullOrEmpty(value))
        {
            WriteIndentIfNeeded();
            _sb.Append(value);
        }

        return this;
    }

    public CSharpSourceBuilder Append(char value)
    {
        if (value == '\n')
        {
            _sb.Append('\n');
            _atLineStart = true;
        }
        else
        {
            WriteIndentIfNeeded();
            _sb.Append(value);
        }

        return this;
    }

    public CSharpSourceBuilder Append(
        [InterpolatedStringHandlerArgument("")] ref InterpolatedStringHandler handler
    )
    {
        _ = handler;
        return this;
    }

    public CSharpSourceBuilder AppendLine()
    {
        _sb.AppendLine();
        _atLineStart = true;
        return this;
    }

    public CSharpSourceBuilder AppendLine(string? value)
    {
        if (!String.IsNullOrEmpty(value))
        {
            WriteIndentIfNeeded();
            _sb.Append(value);
        }

        _sb.AppendLine();
        _atLineStart = true;
        return this;
    }

    public CSharpSourceBuilder AppendLine(
        [InterpolatedStringHandlerArgument("")] ref InterpolatedStringHandler handler
    )
    {
        _ = handler;
        _sb.AppendLine();
        _atLineStart = true;
        return this;
    }

    public override string ToString()
    {
        return _sb.ToString();
    }

    private void WriteIndentIfNeeded()
    {
        if (_atLineStart)
        {
            if (IndentLevel > 0)
            {
                _sb.Append(' ', IndentLevel * SpacesPerIndent);
            }

            _atLineStart = false;
        }
    }

    private void AppendAligned(string? value, int alignment)
    {
        var text = value ?? String.Empty;
        if (alignment == 0)
        {
            Append(text);
            return;
        }

        var leftAlign = alignment < 0;
        var width = leftAlign ? -(long)alignment : alignment;
        var padding = width - text.Length;
        if (padding <= 0)
        {
            Append(text);
            return;
        }

        WriteIndentIfNeeded();
        if (leftAlign)
        {
            _sb.Append(text);
            _sb.Append(' ', (int)padding);
        }
        else
        {
            _sb.Append(' ', (int)padding);
            _sb.Append(text);
        }
    }

    private void AppendAligned(char value, int alignment)
    {
        if (alignment == 0)
        {
            Append(value);
            return;
        }

        var leftAlign = alignment < 0;
        var width = leftAlign ? -(long)alignment : alignment;
        var padding = width - 1;
        if (padding <= 0)
        {
            Append(value);
            return;
        }

        WriteIndentIfNeeded();
        if (leftAlign)
        {
            _sb.Append(value);
            _sb.Append(' ', (int)padding);
        }
        else
        {
            _sb.Append(' ', (int)padding);
            _sb.Append(value);
        }

        if (value == '\n')
        {
            _atLineStart = true;
        }
    }

    internal struct IndentScope : IDisposable
    {
        private CSharpSourceBuilder? _builder;

        internal IndentScope(CSharpSourceBuilder builder)
        {
            _builder = builder;
        }

        public void Dispose()
        {
            var builder = _builder;
            if (builder is not null)
            {
                _builder = null;
                builder.Unindent();
            }
        }
    }

    internal struct BlockScope : IDisposable
    {
        private CSharpSourceBuilder? _builder;
        private readonly string? _closeSuffix;

        internal BlockScope(CSharpSourceBuilder builder, string? closeSuffix)
        {
            _builder = builder;
            _closeSuffix = closeSuffix;
        }

        public void Dispose()
        {
            var builder = _builder;
            if (builder is not null)
            {
                _builder = null;
                builder.CloseBrace(_closeSuffix);
            }
        }
    }

    [InterpolatedStringHandler]
    internal readonly ref struct InterpolatedStringHandler
    {
        private readonly CSharpSourceBuilder _builder;

        public InterpolatedStringHandler(
            int literalLength,
            int formattedCount,
            CSharpSourceBuilder builder
        )
        {
            _ = literalLength;
            _ = formattedCount;
            _builder = builder;
        }

        public void AppendLiteral(string value)
        {
            _builder.Append(value);
        }

        public void AppendFormatted(string? value)
        {
            _builder.Append(value);
        }

        public void AppendFormatted(string? value, int alignment, string? format = null)
        {
            _ = format;
            _builder.AppendAligned(value, alignment);
        }

        public void AppendFormatted(char value)
        {
            _builder.Append(value);
        }

        public void AppendFormatted(char value, int alignment)
        {
            _builder.AppendAligned(value, alignment);
        }

        public void AppendFormatted(bool value)
        {
            _builder.Append(value ? "True" : "False");
        }

        public void AppendFormatted(int value)
        {
            _builder.Append(value.ToString(CultureInfo.InvariantCulture));
        }

        public void AppendFormatted(long value)
        {
            _builder.Append(value.ToString(CultureInfo.InvariantCulture));
        }

        public void AppendFormatted<T>(T value)
        {
            _builder.Append(FormatInvariant(value, format: null));
        }

        public void AppendFormatted<T>(T value, string? format)
        {
            _builder.Append(FormatInvariant(value, format));
        }

        public void AppendFormatted<T>(T value, int alignment)
        {
            _builder.AppendAligned(FormatInvariant(value, format: null), alignment);
        }

        public void AppendFormatted<T>(T value, int alignment, string? format)
        {
            _builder.AppendAligned(FormatInvariant(value, format), alignment);
        }

        public void AppendFormatted(object? value, int alignment = 0, string? format = null)
        {
            _builder.AppendAligned(FormatInvariant(value, format), alignment);
        }

        [SuppressMessage(
            "Performance",
            "CA1800:Do not cast unnecessarily",
            Justification = "Pattern matching into an IFormattable local boxes value types; modern JIT elides the cast when guarded by 'is IFormattable'."
        )]
        [SuppressMessage(
            "Style",
            "IDE0038:Use pattern matching",
            Justification = "Pattern matching into an IFormattable local boxes value types."
        )]
        private static string? FormatInvariant<T>(T value, string? format)
        {
            if (value is IFormattable)
            {
                return ((IFormattable)value).ToString(format, CultureInfo.InvariantCulture);
            }

            return value?.ToString();
        }
    }
}
