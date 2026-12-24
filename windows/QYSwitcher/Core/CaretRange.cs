namespace QYSwitcher.Core
{
    /// <summary>
    /// The selection of a field (a collapsed selection is the caret) kept across a whole-field replacement,
    /// so that the cursor stays where the user left it instead of jumping to the start or the end.
    /// </summary>
    public struct CaretRange
    {
        public readonly int Start;
        public readonly int End;

        public CaretRange(int start, int end)
        {
            Start = start;
            End = end;
        }

        /// <summary>Fits the offsets into the replacement text: an offset past its end goes to the end.</summary>
        public static CaretRange Clamp(int start, int end, int length)
        {
            if (length < 0) length = 0;
            start = ClampValue(start, length);
            end = ClampValue(end, length);
            if (end < start) end = start;
            return new CaretRange(start, end);
        }

        private static int ClampValue(int value, int length)
        {
            if (value < 0) return 0;
            if (value > length) return length;
            return value;
        }
    }
}
