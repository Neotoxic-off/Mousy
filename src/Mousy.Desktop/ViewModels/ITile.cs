using Mousy.Core;

namespace Mousy.Desktop.ViewModels;

/// <summary>A tile of a bento grid: its kind picks its view and its size (TileSpans).</summary>
internal interface ITile
{
    TileKind Kind { get; }
}
