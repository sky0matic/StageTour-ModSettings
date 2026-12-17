# Built with AI

**Stage Tour Mod Settings** was built with AI assistance: its code, documentation and research notes were written by Claude (Anthropic), working through Claude Code, under the direction of a human developer.

## How it was made

- The developer set the goals and design decisions, and tested every build in the game, reporting what worked, what crashed and what looked wrong.
- The AI read the game's decompiled interop assemblies (method signatures and fields only, no game source code), wrote the code, built it and read the game and BepInEx logs after each test.
- Crashes and visual issues found in testing were fixed in later builds. Notes on what was learned about the game are in `docs/`.

## What this means for you

- The code has been tested in play on one Linux PC, not reviewed line by line by an experienced human modder. Bugs may remain, and other setups (Windows/Proton, other hardware, other mods) are untested.
- The Mods screen is built at runtime by copying the game's own menus. A game update that changes those menus can break it; the mod then logs a warning and falls back where it can.
- It is provided as is, with no warranty. Back up your config files (`BepInEx/config/`) if you care about them.
- Mods are for offline play. This mod doesn't touch scoring, saves or online features, but using mods in online modes may break the game's terms.

If you find a problem, please report it with your `BepInEx/LogOutput.log` and, for crashes, the console output (see the README).
