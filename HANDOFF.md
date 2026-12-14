# Kain Na! — Handoff notes for the next AI

Last updated: 2026-11-30. Latest commit on `main`: `5b24fab` (all 54 play tests pass, 1 skipped).

## What this is
**Kain Na! (Carinderia)** is a cozy 3D mobile game where you run a Filipino carinderia (food stall). It is built in **Unity 6000.6.11f1** with C# and a UI written entirely in **IMGUI** (OnGUI) — there are no uGUI canvases. The text is bilingual: `Lang.T("Filipino", "English")`.

- **Owner:** Alfie (GitHub `wagkangmalikot`). He talks to Claude only on his phone, so keep replies short.
- **Repo:** `github.com/wagkangmalikot/Carinderia`.
  - `main` holds the source.
  - `gh-pages` holds the WebGL build (GitHub Pages, for iPhone testers).
- **Laptop project:** `C:\xampp\htdocs\Test\Carinderia` (Windows). The Unity editor runs there.
- **Container clone (previous AI):** `/home/claude/carinderia-repo`. Files were edited there and copied to the laptop.

## Standing rules from the owner
- **Don't deploy to the web** (gh-pages) unless he asks again. Last web deploy: 2026-12-01, guide box→Storage fix, seam-free spotlight, full screen on tap (main 9fdb998).
- **Don't build an APK** unless he asks.
- **Never touch his real save while testing in the editor.** Use Play mode only to look at things. Don't press "Done" in the Decorate or Customize-staff screens (both call `SaveGame`). Stop Play mode to leave.
- Commit and push to `main` after each verified change. End commit messages with the attribution lines the session requires.

## Workflow that worked
1. Edit the files and do a quick compile check against stub files if you have them. The previous AI used `/home/claude/check/UnityStubs.cs` + `TestStubs.cs` with mcs. Those stubs are not in the repo.
2. Copy the changed files to the laptop. Then read them back from the laptop and compare, because stale uploads happened. Wait about 8 s after writing the output file before copying it.
3. In Unity, press **Ctrl+R** to recompile, then run the menu **Kain Na → Run All Play Tests**. The report goes to `TestResults/playmode.txt`; the first line should read `DONE passed=N failed=0`.
4. To check visually: press Play, then **Continue** on the main menu, look around, and stop Play.
5. Unity Hub sometimes pops up in front of the editor. Close it (top-right X), then move the mouse away.

Other Kain Na menu items:
- Apply Mobile Settings
- Build Android APK
- Build Web (WebGL) → `Editor/CIBuild.cs`
- Open Main Scene

## Code map (`Assets/Carinderia/`)

### GameManager: one partial class split across files
| File | What it holds |
|---|---|
| `GameManager.cs` | Core loop and phases (Prep → Service → Closing). Service clock, HUD, modals (`Modal` enum), recipe picker ("What will you cook?" with have/need chips, Cook / Cook anyway / Order missing / No time left), upgrades list, `DrawMessage` (message bar that grows to fit its text), `WorldButton` (tap buttons placed over the 3D scene) |
| `GameManager.Delivery.cs` | Order screen and deliveries: cart, quick add, `ReceiveBox` / `ReceiveIngredient` |
| `GameManager.Tutorial.cs` | Kid-friendly guide: picture card (Order → Cook → Serve → Get paid), short steps, spotlight + bouncing arrow (`icon_point`), points at the view button when the target is in another view, Order-screen pointers (`OrderGuideStage`: rice → quick add → place order), patience frozen on day 1 (`PatienceRate`, tests set `FreezePatienceInGuide=false`), skip needs 2 taps. Guided first run: only the highlighted target takes taps (`TutorialInputGate` at the top of OnGUI + `TutorialAllows` in HandleWorldTap; tests set `GuideBlocksInput=false`); free-play steps (`free`) unblock; chapters for cleaning, day summary, buying an upgrade, next day and the loan (day 2, `StartTutorialAtLoan` on resume) |
| `GameManager.Story.cs` | Story scenes: movie bars, talk box with speaker tag, picture, type-on text, Next, choices on the last line; a line can `waitFor` something |
| `GameManager.LoanScene.cs` | Mang Kanor's loan scene: broke morning (day > 1, no 5-6 loan) or first Loan tap. He rides in (`DeliveryRun.hold/onArrive`), explains 5-6, choices Borrow / Other amounts / No thanks (suki fallback). First collection explained. Tests set `LoanScenes=false` |
| `GameManager.UiSize.cs` | Text size: `VirtualHeight` 720 / 630 / 560 (Normal / Big / Bigger), Auto = Big on phones; Settings button cycles. `K` follows VirtualHeight. `BeginFit/EndFit` shrink tall fixed panels (recipe picker, mini-game) |
| `GameManager.SoldOut.cs` | `StockOf`, `FreeServings`. When something sells out, customers swap to another item in the same category (drink↔drink, ulam↔ulam, snack↔snack) or leave |
| `GameManager.Dining.cs` | Dine-in perks: extra orders (drinks 30%), clean-table tips, reputation |
| `GameManager.Events.cs` | Fiesta every 7th day, Payday every 15th day (bigger crowd and tips) |
| `GameManager.Decor.cs` | Decorate mode: 0.5 m grid in 4 floor zones; drag, rotate, recolour, sell at 50%; saved in `SaveData.decor` |
| `GameManager.StaffLook.cs` | Customize-staff / "Itsura mo" screen: preview rendered to a RenderTexture (sways, doesn't spin); tabs Body / Hair / Face / Clothes (drag-scroll if they don't fit). Your avatar also gets boy/girl (`Staff_OwnerM` / `Staff_OwnerF`), 12 hair styles, mouth, glasses and hat style (swappable meshes from `build_staff_faces.py`) |
| `GameManager.Looks.cs` | Avatar unlocks (barong/Filipiniana at day 7, hard hat at renovation, chef jacket as a restaurant), "Bahala na!" random look, "Gaya ko" (staff copies your face), hairnet/mask/toque helps at inspection, emotes (cheer on 3 stars, sweat in the rush, droop on burnt), `Lang.Fill` tokens `{ka}` `{boss}` `{iho}` `{name}` (Kuya/Ate + your name) |
| `GameManager.Photo.cs` | Photo mode (phone app "Litrato"): no HUD, pick a view + pose, snap with the store name; Android Gallery via MediaStore, WebGL share/download (`KainNaPhoto` in the jslib) |
| `GameManager.Jobs.cs` | 3 daily jobs ("Gawain" button, LeftSlot(4)) with stickers; sticker album phone app |
| `GameManager.Suki.cs` | Each regular has a usual request; "Hiling?" world button at the counter, pick the right one for a tip bonus (bigger if remembered) |
| `GameManager.Keypad.cs` | On-screen ABC keypad for the name and store-name screens, and `PollKeyboard` (keeps phone-keyboard text when it's closed by back / tapping outside) |
| Other partials | `Loan`, `MainMenu`, `Pantry`, `Progress`, `Juice` |

### Other scripts
- `GameData.cs` — ingredient, recipe and drink definitions; `SaveData` (decor, staffLooks, extraTable, …); Cozy score formula.
- `StallBuilder.cs` — builds the 3D stall: trays (rice and drinks slots are last), drink station, snack tray, banderitas for fiesta, extra table, staff.
- `CustomerSpawner.cs` / `Customer.cs` — generate orders from what is in stock. Merienda orders are snacks plus a drink. Handle dine-in/takeout and extra wants.
- `StaffLook.cs` — recolours swatches on a per-staff copy of the palette texture and toggles the eye meshes. Blender adds `.00N` suffixes to mesh names; `BaseName` strips them.
- `DecorLibrary.cs` — 12 procedurally built decorations with prices.
- `DrinkStation.cs` — the drinks crate and jug.
- `RicePot.cs` — the cooker empties when rice goes to the display, so a reserve batch can be cooked.
- `UiKit.cs` — all GUI styles.
  - `Button(fill, size)` needs a rect at least 66 px tall.
  - For anything shorter, use `ButtonH(height, …)` or `ButtonFor(rect, …)`, which switch to `ButtonSmall`. Shorter rects with the big style draw broken stripes.
- `PaymentController.cs` / `CashDrawer.cs` — giving change. No peso values are shown on the drawer.
- Small utilities: `Performance.cs` (WebGL quality), `Music.cs` (speeds up during rush), `Ambience.cs` (crowd loop), `Sfx.cs`, `TapInput.cs`.
- `TestHooks.cs` — `Test_*` helpers. `Tests/CarinderiaPlayTests.cs` holds tests T01–T54.

### Assets and tools
- Models: `Resources/` holds the FBX models plus `palette.png`, an 8×10 grid of 32 px swatches with readable pixels.
- Model and icon generation: Blender scripts in `Tools/Blender/` (bpy).
  - `build_assets.py` — models.
  - `build_ingredients.py` — ingredient icons. Keep `OUTLINE_PROPS = False`, otherwise the icons render black.
  - `build_staff_faces.py` — staff eye meshes.
- Sound: `Tools/Audio/make_sfx*.py`, `make_music.py`.
- WebGL template: `Assets/WebGLTemplates/KainNa/`. Builds use gzip with decompression fallback and hashed file names (this fixed a browser-cache crash), ASTC textures, and IL2CPP Master.

## Game rules worth knowing
- **Service time:** lunch runs 240 s, then merienda runs 100 s, but only once a merienda recipe (bananacue or turon) is unlocked. The HUD shows the time left.
- **Rice:** listed first in the ingredient lists, and the guide reminds players to buy it.
- **Drinks:** softdrinks and gulaman, always available in the market.
- **Cozy score:** upgrades plus decorations, `min(4, decor/2)`. It raises tips.

## Done this session (oldest → newest)
1. Fixed the guide covering the customer's order; added a "receive the order" guide step; fixed the Skip button.
2. Customers only order food that is available, and swap or leave when something sells out.
3. Web build on GitHub Pages for iPhone (the APK still builds too).
4. Rice first in lists plus a guide reminder; rice cooker empties so a reserve can be cooked.
5. Removed peso values from the cash drawer.
6. "What will you cook?" shows have/missing ingredients and an "Order missing" button.
7. Longer selling time, time-left display, "No time left" state.
8. Dine-in perks 1–5; easier-to-tap dining cleanup.
9. iPad lag fixed (web performance settings). The owner confirmed it.
10. New features: drinks, merienda rush, weekly events (fiesta/payday), sound polish.
11. Counter view reframed so labels don't overlap and Adobo isn't hidden under the Storage button.
12. Decorate mode (store decorations you can move and edit) and staff customization (colours and eye styles).
13. Message bar grows to fit long text; the put-away list is shortened to "+N more".
14. Short buttons fixed across the game (`ButtonSmall` / `ButtonH`).

## Not yet checked in-game
- Merienda trays
- Fiesta flags
- New sounds and the music speed-up

## Ideas the owner may ask for next
- Deploying the new features to the web (only when he says so).
- An APK build.
- More decorations and staff options.
- Balancing prices and timers.
