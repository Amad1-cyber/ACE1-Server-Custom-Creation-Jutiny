# ACE1 Server Custom Creation "Jutiny"

Custom content and tooling for **Jutiny**, an Asheron's Call emulator server built on ACE (ACEmulator).

| Folder | Contents |
| --- | --- |
| `Tools/JutinyRules` | Server mod: rules, quests, housing, alignment |
| `Tools/JutinyExport` | DAT patching and content export tool |
| `Tools/JutinyServerGUI` | Server control panel |
| `Tools/JutinyBuilder`, `Tools/JutinyRules.Checks` | Helper and check projects |
| `Mods/JutinyRules` | Mod metadata and settlement layout |
| `Build` | Content SQL, JSON manifests and implementation notes |

See `Tools/JutinyUpdate-README.txt` and `Tools/StoryPhase1-README.txt` for features and rebuild steps.
Scripts expect the project to live at `C:\ACE`.

## Not included

You need to supply these yourself:

- Asheron's Call `.dat` files and client packs
- ACE server binaries, `Config.js` and databases
- Third-party tools (WorldBuilder, ILSpy) and 3D model assets

Set `PublicIP` in `version.json`, and set the `MYSQL_PWD` environment variable for database scripts.