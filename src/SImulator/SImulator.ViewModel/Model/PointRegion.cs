namespace SImulator.ViewModel.Model;

/// <summary>Object bounds relative to the original image, in the range from zero to one.</summary>
public readonly record struct PointRegion(double Left, double Top, double Right, double Bottom)
{
    public bool Contains(double x, double y) => x >= Left && x <= Right && y >= Top && y <= Bottom;
}
