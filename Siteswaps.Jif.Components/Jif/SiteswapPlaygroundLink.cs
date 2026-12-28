using System.Text;

namespace Siteswaps.Jif.Components;

/// <summary>Builds links using LZ-String URI encoding. See LZ-String-LICENSE.txt.</summary>
public static class SiteswapPlaygroundLink
{
    private const string Alphabet =
        "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+-";

    public static string Create(string json) =>
        "https://diagonalrewards.com/juggling/siteswap-playground/?tab=jif&subtab=jif-editor&jif="
        + Uri.EscapeDataString(Compress(json));

    private static string Compress(string input)
    {
        var dictionary = new Dictionary<string, int>(StringComparer.Ordinal);
        var pending = new HashSet<string>(StringComparer.Ordinal);
        var output = new StringBuilder();
        var nextCode = 3;
        var width = 2;
        var remaining = 2;
        var buffer = 0;
        var bitCount = 0;

        void Write(int value, int bits)
        {
            for (var i = 0; i < bits; i++)
            {
                buffer = (buffer << 1) | (value & 1);
                value >>= 1;
                if (++bitCount != 6)
                    continue;

                output.Append(Alphabet[buffer]);
                buffer = 0;
                bitCount = 0;
            }
        }

        void Advance()
        {
            if (--remaining != 0)
                return;

            remaining = 1 << width;
            width++;
        }

        void Emit(string word)
        {
            if (pending.Remove(word))
            {
                var character = word[0];
                Write(character < 256 ? 0 : 1, width);
                Write(character, character < 256 ? 8 : 16);
                Advance();
            }
            else
            {
                Write(dictionary[word], width);
            }
            Advance();
        }

        var current = "";
        foreach (var character in input)
        {
            var symbol = character.ToString();
            if (dictionary.TryAdd(symbol, nextCode))
            {
                nextCode++;
                pending.Add(symbol);
            }

            var combined = current + symbol;
            if (dictionary.ContainsKey(combined))
            {
                current = combined;
                continue;
            }

            Emit(current);
            dictionary.Add(combined, nextCode++);
            current = symbol;
        }

        if (current.Length > 0)
            Emit(current);

        Write(2, width);
        do
        {
            Write(0, 1);
        } while (bitCount != 0);

        return output.ToString();
    }
}
