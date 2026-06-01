using Content.Shared._vg.Medical.Sleeper;

namespace Content.Client._vg.Medical.Sleeper;

/// <summary>
/// Concrete client-side instance of <see cref="SharedSleeperSystem"/>. The
/// shared system is abstract, so without this subclass the engine never
/// instantiates it on the client — and the drag-drop event handlers
/// (CanDropTargetEvent, DragDropTargetEvent) are never subscribed,
/// suppressing the drop outline.
/// </summary>
public sealed class SleeperSystem : SharedSleeperSystem;
