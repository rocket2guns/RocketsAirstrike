using System;
using Brutal.Strings;

namespace AirstrikeMod
{
    public static class CharBuffer
    {
        public const int _128 = 128;
        public const int _256 = 256;
        public const int _512 = 512;
        public const int _1024 = 1024;
        public const int _2048 = 2048;
    }

    /// <summary>Appends clamp at the buffer end and silently truncate; the last slot is reserved for BRUTAL's terminator.</summary>
    public ref struct SpanBuilder
    {
        private readonly Span<char> _buffer;
        private ValueStringBuilder<char> _builder;

        public SpanBuilder(Span<char> buffer)
        {
            _buffer = buffer;
            _builder = new ValueStringBuilder<char>(buffer);
        }

        public ReadOnlySpan<char> Written => _builder.WrittenSpan;
        public int Length => _builder.Length;
        public bool IsEmpty => _builder.Length == 0;

        public void Append(scoped ReadOnlySpan<char> s)
        {
            var len = Math.Min(s.Length, _builder.Capacity - _builder.Length);
            s[..len].CopyTo(_buffer[_builder.Length..]);
            _builder.Advance(len);
        }

        public void Append(char c) => Append(new ReadOnlySpan<char>(in c));

        public void Append<T>(T value, string format = null) where T : ISpanFormattable => _builder.TryAppend(value, 0, format);

        public void AppendLine() => Append('\n');

        public void Clear() => _builder.Clear();

        public override string ToString() => new string(_builder.WrittenSpan);
    }
}
