# Kain Na! – Carinderia

A cozy 3D mobile game about running a Filipino carinderia: shop at the palengke, cook ulam in the kaldero, serve combo orders, give the right sukli, and grow your stall.

Built with **Unity 6000.6.11f1** and cute low-poly chibi models made in **Blender** (pastel palette, soft beveled edges, checkered floor).

## Play it

1. Clone this repo.
2. Unity Hub → **Add → Add project from disk** → choose the cloned folder → open with **6000.6.11f1**.
3. Press **▶ Play**. The game starts in any scene, so there's no setup.
4. In the Game view, set the aspect to **16:9** to see it like a phone.

## What's in the game

- **Ingredient delivery:** order any time with the Order button. During the day a box arrives in the kitchen after 15 s (₱20 fee); tap it to unpack. Orders placed after closing arrive free the next morning.
- **Cooking:** a timing mini-game for each step; 1–3 stars; food burns if left too long.
- **Rice:** cook 8 cups per kilo at the pot; serve from the pot or the rice tray on the counter.
- **Serving:** combo orders (ulam + rice), patience bars, wrong-item frowns.
- **Sukli:** customers pay with bills; the change due is shown, and you build it from coins and bills. Short change must be fixed; too much loses money (unless the customer is honest).
- **Dine-in:** about 6 in 10 customers sit and eat, then leave a dirty plate to clean.
- **Zoom:** tap the kitchen, dining area or counter to zoom in (you must be zoomed in to cook, serve or clean). Orders show only at the counter.
- **Cleanup:** clear plates, wipe tables, sweep spills.
- **Sound:** 17 original effects (Tools/Audio/make_sfx.py), Sound ON/OFF.
- **Closing:** earnings summary, sell leftovers, perishables spoil overnight.
- **Staff:** hire a Cleaner (plates, tables, spills), Stocker (unpacks deliveries) or Rice cook (keeps rice going). Each does one job; wages are paid at closing.
- **Upgrades:** 3rd burner, extra counter spot, electric fan, tarp signage, new recipes (Menudo, Pinakbet).
- **Suki loan:** if you're too broke to cook, your suki vendor lends you ₱250, repaid from sales.
- **English / Filipino:** the switch is at the top right.
- **Saving:** autosaves at the end of each day.

## Project layout

| Path | What |
|---|---|
| `Assets/Carinderia/Scripts/` | Game code (assembly `Carinderia`) |
| `Assets/Carinderia/Tests/` | 18 automated Play Mode tests (assembly `Carinderia.Tests`) |
| `Assets/Carinderia/Editor/` | Editor helper: stops Play mode when scripts change |
| `Assets/Carinderia/Resources/CarinderiaModels/` | FBX models + `palette.png` (one shared texture) |
| `Tools/Blender/build_assets.py` | Rebuilds every model from code: run it in Blender (Scripting tab) or with the `bpy` module |

Key scripts: `GameManager` (day loop, UI, saving), `StallBuilder` (layout), `GameData` (recipes, prices, balance), `Customer`/`CustomerSpawner`, `PaymentController` (sukli), `CookingMiniGame`, `Lang` (EN/FIL).

## Credits

- Font: [Fredoka](https://github.com/google/fonts/tree/main/ofl/fredoka) by Milena Brandão, SIL Open Font License (`Resources/CarinderiaUI/Fredoka-OFL.txt`). Static SemiBold/Bold instances with an added ₱ glyph.
- Icons: drawn for this game by `Tools/UI/make_ui_icons.py`.

## Tests

**Window → General → Test Runner → PlayMode → Run All.** Tests use their own save file, so your real save isn't touched.

## Status

Playable prototype with the cozy UI (rounded buttons, cream panels, Fredoka font, line icons), drawn with Unity IMGUI via `UiKit.cs`. Next up: test on Android, final UI, sound, and more recipes.
