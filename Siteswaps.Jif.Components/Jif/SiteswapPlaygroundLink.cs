using System.Text;

namespace Siteswaps.Jif.Components;

/// <summary>Builds links using LZ-String URI encoding. See LZ-String-LICENSE.txt.</summary>
public static class SiteswapPlaygroundLink
{
    private const string Alphabet =
        "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+-";

    public static string Create(string json) =>
        "https://diagonalrewards.com/juggling/siteswap-playground/?tab=jif&subtab=jif-editor&jif="
        + Uri.EscapeDataString(new Encoder().Compress(json));

    private sealed class Encoder
    {
        private readonly Dictionary<string, int> _dictionary = new(StringComparer.Ordinal);
        private readonly HashSet<string> _pending = new(StringComparer.Ordinal);
        private readonly StringBuilder _output = new();
        private int _nextCode = 3;
        private int _width = 2;
        private int _remaining = 2;
        private int _buffer;
        private int _bitCount;

        public string Compress(string input)
        {
            var current = "";
            foreach (var character in input)
            {
                var symbol = character.ToString();
                if (_dictionary.TryAdd(symbol, _nextCode))
                {
                    _nextCode++;
                    _pending.Add(symbol);
                }

                var combined = current + symbol;
                if (_dictionary.ContainsKey(combined))
                {
                    current = combined;
                    continue;
                }

                Emit(current);
                _dictionary.Add(combined, _nextCode++);
                current = symbol;
            }

            if (current.Length > 0)
                Emit(current);

            Write(2, _width);
            _output.Append(Alphabet[_buffer << (6 - _bitCount)]);
            return _output.ToString();
        }

        private void Write(int value, int bits)
        {
            for (var i = 0; i < bits; i++)
            {
                _buffer = (_buffer << 1) | (value & 1);
                value >>= 1;
                if (++_bitCount != 6)
                    continue;

                _output.Append(Alphabet[_buffer]);
                _buffer = 0;
                _bitCount = 0;
            }
        }

        private void Advance()
        {
            if (--_remaining != 0)
                return;

            _remaining = 1 << _width;
            _width++;
        }

        private void Emit(string word)
        {
            if (_pending.Remove(word))
            {
                var character = word[0];
                Write(character < 256 ? 0 : 1, _width);
                Write(character, character < 256 ? 8 : 16);
                Advance();
            }
            else
            {
                Write(_dictionary[word], _width);
            }
            Advance();
        }
    }
}
