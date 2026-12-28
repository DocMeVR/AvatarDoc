# How AvatarDoc is built

For people who change the code. What the tool does for a creator, and what ends up on the avatar, is on the docs site under [How it works](https://docmevr.github.io/AvatarDoc/how-it-works/upload/). This page holds the decisions behind the code and shows where things are.

AvatarDoc turns a list of entries on a component into an expressions menu, parameters and animator layers. It does so on NDMF's copy of the avatar, when the avatar is uploaded or Play is pressed. The scene and the creator's assets are never changed by a build.

## Decisions

| Decision | Why |
|---|---|
| An NDMF plugin | NDMF gives the copy to work on, the same build in Play mode, the scene preview, an error window and a fixed order with Modular Avatar. |
| One component type | The avatar's own menu and the menu inside an outfit prefab are the same component. Every one of them shows the merged result. |
| A flat list of entries with parent ids | Unity cannot serialize a class that contains itself. A flat list works with prefabs, Undo and reordering. |
| A layer per control, with a clip for off and a clip for on | It is right with Write Defaults on and off, and it can be read in the Animator window. |
| Held shapes get a layer of their own, with Write Defaults off, at the end of FX | While the entry is off, that layer writes nothing, so face tracking and blinking keep the shape. |
| Parameters are named after the entry, not after its place in the menu | A toggle that moves to another submenu keeps the value VRChat saved for it. |
| Blend shape triggers read a hidden parameter | An animator cannot read a blend shape. The build copies the curve of the shape into a parameter in every clip that moves it. |
| VRCFury is matched by name | There is no C# reference to it, so AvatarDoc works with and without VRCFury. Modular Avatar code sits behind `DOCME_MA`. |
| One plan for the inspector and the build | Both read `MenuModel` and the planners, so a creator sees a message before the upload that would stop on it. |
| One view with two hosts | The inspector and the AvatarDoc window show the same UI Toolkit view. |

## The four passes

`Editor/Build/AvatarDoctorPlugin.cs` sets the order.

1. **Resolving, after Modular Avatar.** `RemovalPrepare` works out which parameters and layers the removed menu items free, while the controllers are still whole.
2. **Transforming, before Modular Avatar.** `AvatarDoctorBuilder` builds the menu, the parameters and the layers. An error stops it before the avatar changes.
3. **Transforming, after Modular Avatar.** `ShapesBuilder`, `OverrideBuilder` and `MenuEditApplier` work on what Modular Avatar added.
4. **Optimizing, before the Avatar Optimizer.** `FinishAfterOtherTools` is the first point where every layer of every tool exists. Who else moves a shape can only be decided here, so everything that depends on it happens here.

VRCFury is not an NDMF tool. It runs between the third and the fourth pass.

## Where things are

| Folder | What is in it |
|---|---|
| `Runtime` | The components and the data they save. Changing a field here changes creators' scenes. |
| `Editor/Core` | The merged menu (`MenuModel`), the planners for parameters, triggers and removals, and the messages. |
| `Editor/Build` | The passes and everything that writes clips, layers, parameters and menus. |
| `Editor/Preview` | The scene preview and the test hand. |
| `Editor/Import` | Reading menus, layers and other tools' components, and converting them into entries. |
| `Editor/Outfits` | The outfit set window's logic. |
| `Editor/Localization` | The language files and the code that reads them. See [translating.md](translating.md). |
| `Editor/Introspection` | Tells NDMF which parameters AvatarDoc adds. |
| `Editor/UI` | The view, its panels and pickers, and `AvatarPlanCache`, which keeps the plan of each avatar until something it reads changes. |
| `Tests/Editor` | The tests. `TestAvatar` builds an avatar in code, and `LayoutProbe` lays a view out in a real window. |

## Rules that are easy to break

- **An idle layer writes nothing.** A pin layer sits last in FX. A rest value in its idle state would hold the shape on every frame, over face tracking. The rest value goes into the `Reset` state, which plays for one frame.
- **Shapes VRChat blinks or speaks with are special.** VRChat stops moving a shape as soon as any layer writes it.
- **Parameters keep their order.** VRChat syncs them by their place in the list, so the PC and the Quest version of an avatar need the same list. An entry left out on one platform still adds its parameter.
- **A name is saved data.** VRChat saves a value under its parameter's name, so a changed naming rule loses what players saved.
- **Every write checks the lock and records Undo.**
- **Nothing walks the avatar on every refresh.** The view asks `AvatarPlanCache`.

## Limits

- No two axis or four axis puppets, and no buttons that let go by themselves.
- No merging of meshes or bones. Modular Avatar and the Avatar Optimizer do that.
- AvatarDoc runs on VRChat avatars only.
