using Content.Shared.Body;
using Content.Shared.DragDrop;

namespace Content.Shared._VG.Medical;

/// <summary>
/// Client-visible portion of the IV drip behaviour.
/// Marks the drip as draggable and validates drop targets so the client
/// highlights a mob as a valid drop target when the drip is dragged onto it.
/// All actual attach / draw / inject logic runs on the server in IVDripSystem.
/// </summary>
public sealed class SharedIVDripSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<IVDripComponent, CanDragEvent>(OnCanDrag);
        SubscribeLocalEvent<IVDripComponent, CanDropDraggedEvent>(OnCanDropDragged);
    }

    private void OnCanDrag(Entity<IVDripComponent> ent, ref CanDragEvent args)
    {
        args.Handled = true;
    }

    private void OnCanDropDragged(Entity<IVDripComponent> ent, ref CanDropDraggedEvent args)
    {
        if (args.Handled)
            return;

        args.CanDrop = HasComp<BodyComponent>(args.Target);
        args.Handled = true;
    }
}
