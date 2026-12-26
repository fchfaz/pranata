namespace Pranata.Core;

/// <summary>Pairs mouse presses into double-clicks; a low-level mouse hook only reports presses.</summary>
public class DoubleClick
{
    (uint Time, int X, int Y)? first;

    public void Reset() => first = null;

    public bool Press(uint time, int x, int y, uint maxTime, int width, int height)
    {
        if (first is { } f && unchecked(time - f.Time) <= maxTime &&
            Math.Abs(x - f.X) <= width / 2 && Math.Abs(y - f.Y) <= height / 2)
        {
            first = null; // a third press starts over
            return true;
        }
        first = (time, x, y);
        return false;
    }
}
