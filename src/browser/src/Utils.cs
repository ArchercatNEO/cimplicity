using System.Diagnostics;

namespace Cimplicity.Browser;

public class Xdg
{
    public static string GetDataHome(string app)
    {
        string? xdgPath = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
        if (xdgPath != null)
        {
            string dataPath = Path.Combine(xdgPath, $"/{app}");
            return dataPath;
        }

        string? home = Environment.GetEnvironmentVariable("HOME");
        Debug.Assert(home != null, "$HOME being unset is pathologic.");

        return Path.Combine(home, $"/.local/share/{app}");
    }
}

public class Sorter
{
    public static List<T> Sort<T>(Span<T> array, Func<T, T, int> comparer)
    {
        // Mergesort
        if (array.Length == 0)
        {
            return new List<T>();
        }

        if (array.Length == 1)
        {
            // A list of size 1 is guaranteed to be sorted.
            List<T> unit = [.. array];
            return unit;
        }

        int midpoint = array.Length / 2;
        var left = Sort(array[..midpoint], comparer);
        var right = Sort(array[midpoint..], comparer);

        List<T> next = new();
        int i = 0;
        int j = 0;
        while (i < left.Count && j < right.Count)
        {
            int result = comparer(left[i], right[i]);
            if (result <= 0)
            {
                // left <= right
                next.Add(left[i]);
                i += 1;
            }
            else
            {
                next.Add(right[j]);
                j += 1;
            }
        }

        while (i < left.Count)
        {
            next.Add(left[i]);
            i += 1;
        }

        while (j < right.Count)
        {
            next.Add(right[j]);
            j += 1;
        }

        return next;
    }
}