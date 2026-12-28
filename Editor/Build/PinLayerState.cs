#if DOCME_NDMF && DOCME_VRCSDK3A
using System.Collections.Generic;
using UnityEngine;

namespace DocMe.AvatarDoctor.Editor
{
    /// <summary>
    /// The exact, already-deduped names of every pin layer AvatarDoctorBuilder.Run creates, filled by
    /// AnimatorBuilder.BuildPinLayer as it goes. A layer's display name can be spoofed, by an entry named to look
    /// like one or by a merged controller shipping a layer of that exact name; this set is what the build itself
    /// made, so the final pass can move exactly those layers, and only those, without opening the animator
    /// services again to find out whether there is anything to move.
    /// </summary>
    public sealed class PinLayerState
    {
        public bool Ready;
        public readonly HashSet<string> Names = new HashSet<string>();
        /// <summary>
        /// True when there is a named pin layer to move, a binding to release, a shape to copy or a rule curve to
        /// check. Follow distance's own layer, its shared tracking pause layers and every blend shape trigger's layer
        /// are named in here too, since they are all built as pin layers.
        /// </summary>
        public bool HasAny => Names.Count > 0 || Bindings.Count > 0 || PropertyRests.Count > 0 || ShapeMirrors.Count > 0 || HeldCurves.Count > 0 || Resets.Count > 0 || UploadRests.Count > 0;

        /// <summary>The name of the state a layer passes through on its way back to rest.</summary>
        public const string ResetStateName = "Reset";

        /// <summary>
        /// The name of the state a layer with a Reset starts in when it would otherwise start idle: it plays Reset's
        /// clip and passes to Reset, so the rests are written at load.
        /// </summary>
        public const string LoadStateName = "Load";

        /// <summary>
        /// Every layer built with a Reset state, by its exact name, with which of its states named Reset is that one,
        /// counted from 0: a group member can carry the same name. The final pass writes the rest values into it, and
        /// leaves it out again when it ends up with nothing to write.
        /// </summary>
        public readonly Dictionary<string, int> Resets = new Dictionary<string, int>();

        /// <summary>
        /// The name of the idle state of every layer built with a Reset, by the layer's exact name. It is always the
        /// first state of that name in its layer.
        /// </summary>
        public readonly Dictionary<string, string> Idles = new Dictionary<string, string>();

        /// <summary>
        /// Every binding the final pass found another layer owning: a shape there still rests once on the way out, a
        /// property is left to its owner.
        /// </summary>
        public readonly HashSet<UnityEditor.EditorCurveBinding> OwnedByAnotherLayer = new HashSet<UnityEditor.EditorCurveBinding>();

        /// <summary>
        /// The blend shapes of OwnedByAnotherLayer whose owner writes them on every frame, a curve for them in every
        /// clip it plays: a resting pin layer may fade over its rest for these, since the owner decides them anyway. A
        /// Write Defaults on layer that only animates the shape in some states does not count: while it rests it writes
        /// nothing, and the avatar's own value shows through (measured by playback).
        /// </summary>
        public readonly HashSet<UnityEditor.EditorCurveBinding> WrittenEveryFrameByAnotherLayer = new HashSet<UnityEditor.EditorCurveBinding>();

        /// <summary>The shapes whose default look DefaultsApplier found away from their rest (DefaultsApplier.UploadRest), for RestLayerBuilder.</summary>
        public readonly List<DefaultsApplier.UploadRest> UploadRests = new List<DefaultsApplier.UploadRest>();

        /// <summary>
        /// Each blend shape the rest layer writes, with the value it writes on every frame: a resting pin layer shows
        /// that value, not the avatar's own, so it fades only where its Reset agrees with it.
        /// </summary>
        public readonly Dictionary<UnityEditor.EditorCurveBinding, float> RestLayerValues = new Dictionary<UnityEditor.EditorCurveBinding, float>();

        /// <summary>The name the rest layer is built with, unless a layer of that name already exists.</summary>
        public const string RestLayerName = "AD: Rest";

        /// <summary>
        /// One blend shape trigger the final pass still has to connect to its shape: every FX clip that moves the
        /// shape by then gets a curve on Parameter that copies the shape's own curve, and with Replace the shape's
        /// curve itself goes. Done in the final pass so clips Modular Avatar and VRCFury merge in are reached too.
        /// A null Parameter is a Replace trigger that built no layer: its shape's curves stay, and the pass says so.
        /// </summary>
        public sealed class ShapeMirror
        {
            public MenuEntry Entry;
            public SkinnedMeshRenderer Renderer;
            public string Shape;
            public string Parameter;
            public bool Replace;
        }

        public readonly List<ShapeMirror> ShapeMirrors = new List<ShapeMirror>();

        /// <summary>
        /// The pause flags of the driven layers actually built, for BuildTrackingPauseLayers. A layer that was skipped
        /// wrote no flag and is not here.
        /// </summary>
        public readonly List<TouchBuilder.PauseFlag> PauseFlags = new List<TouchBuilder.PauseFlag>();

        /// <summary>
        /// The name Follow distance's shared blink pause layer was built with, if any trigger needed it, so the final
        /// pass can drop it when another system already owns Eyes tracking.
        /// </summary>
        public string BlinkPauseLayerName;
        /// <summary>The same for the shared lip sync pause layer, for Mouth tracking.</summary>
        public string LipSyncPauseLayerName;

        /// <summary>
        /// One blend shape a pin layer writes, with the scene weight it had before AvatarDoc touched it. Recorded where
        /// the layer is built, the only place that knows that weight, and read by the final pass, which decides whether
        /// Reset has to put it back.
        /// </summary>
        public sealed class PinBinding
        {
            public string LayerName;
            public SkinnedMeshRenderer Renderer;
            public string Shape;
            public float RestValue;
        }

        public readonly List<PinBinding> Bindings = new List<PinBinding>();

        /// <summary>One material property channel a trigger's inactive state (a Hold trigger's Off, a Fade
        /// trigger's Far) leaves to the final pass: the layer, the renderer, the animated property name such as
        /// "material._Glow" or "material._Color.r", and the value it rests at. The final pass writes it into that
        /// layer's Reset state only when no other layer owns the binding, by the same rule a pinned shape is handed
        /// back by.</summary>
        public sealed class PropertyRest
        {
            public string LayerName;
            public Renderer Renderer;
            public string Property;
            public float RestValue;
        }

        public readonly List<PropertyRest> PropertyRests = new List<PropertyRest>();

        /// <summary>
        /// One curve a shape set rule wrote: in a toggle's or a Hold trigger's pin state, a Fade contact's Near child,
        /// or a blend shape trigger's driven state or child. Named by layer, state and child, because the final pass
        /// works on virtual objects rebuilt from the committed controller; HeldShapePruner reads it back there.
        /// </summary>
        public sealed class HeldCurve
        {
            public MenuEntry Entry;
            public SkinnedMeshRenderer Renderer;
            public string Shape;
            public string LayerName;
            public string StateName;
            /// <summary>Which of the layer's states named StateName holds the curve, counted from 0, for two states that share a name.</summary>
            public int StateOccurrence;
            /// <summary>The child of the state's blend tree that holds the curve, or -1 when the state's motion is the clip itself.</summary>
            public int Child = -1;
            public ShapeSetValue Value;
            /// <summary>The shape's weight before any AvatarDoc effect touched it (BaseState.WeightOf): what a Default rule holds it at.</summary>
            public float DefaultWeight;
            /// <summary>A shape the descriptor blinks or speaks with, held because the rule's Hold blink or Hold visemes switch is on.</summary>
            public bool Tracked;
        }

        public readonly List<HeldCurve> HeldCurves = new List<HeldCurve>();
    }
}
#endif
