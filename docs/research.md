# Research notes (menus)

From the interop assemblies (decompiled in `../StageTour-MicPassthrough/.decomp`). Signatures only; bodies are stubs.

## Player panel menus (`RebirthClient.Common.Menu.PlayerPanels`)

- Each player has a `PlayerPanel` (in `PlayerPanelContainer`) with a `PanelMenuManager` (`_Menu_k__BackingField`). Menus are `PanelMenu` prefabs pushed on a stack: `PanelMenu.PushMenu(prefab, Il2CppSystem.Action<PanelMenu> onInitialize)`, `PopMenu()`.
- `PanelMenu`: `OnInitialize()` / `OnRefresh()` virtual, parameterless (safe to postfix). Fields: `_Manager_k__BackingField`, `_NavGroup_k__BackingField`, `_MenuLocalizationKey_k__BackingField`, `_AllowPoppingWithBack_k__BackingField`.
- `PanelMenuManager` has a generic list menu: `_customPanelMenuPrefab` (PanelMenu) and `_optionPrefab` (`PanelOptionConfigurator`, `Initialize(string localizedText, bool showArrow, UnityAction onSubmit, UnityAction onSelected)`), used by `PushMenu(string key, bool allowBack, bool hideNavBar, IReadOnlyList<CustomPanelMenuEntry>)`. We instantiate the option prefab ourselves instead of building an Il2Cpp list of structs.
- `ProfileSettingsPanelMenu` (player settings): `_leftyFlipToggle` (ToggleField), `_trackSpeedSlider` (SliderField), `_partyBtn`, `_microphoneBtn`, `_controllerBtn` (GameObjects).
- `MicrophoneSettingsPanelMenu`: `_microphoneVolumeSlider` (SliderField). `AdvancedSettingsPanelMenu`: two ToggleFields and an int SliderField.
- Pause: `RebirthClient.Gameplay.Menu.PausePanelMenu : PanelMenu` (`OnInitialize`, `RestartSong`, `ExitToMusicLibrary`, `_confirmMenuPrefab`, `_gameplayManager`).

## Widgets (`RebirthClient.Common.Menu`, `.Menu.Settings`)

- `Navigatable` → `SubmittableNavigatable` → `ButtonNavigatable` (`_onSubmit`, `_onPlayerSubmit`, `_onHoldSubmit`, `_onSelected`, `AddOnSubmitListener(UnityAction)`), `FieldNavigatable` (editing mode, `HandleInput`).
- `SliderField : FieldNavigatable`: `Initialize(float value, UnityAction<float> set, min, max, step, decimals...)` (Nullable params), `_usePercentFormat`, `_valueText`, `SetValueWithoutNotify`.
- `ToggleField : SubmittableNavigatable`: `Initialize(bool, UnityAction<bool>)`.
- `CarouselField : FieldNavigatable`: `Initialize(int value, IReadOnlyList<string> keys, prefix)`, `_disableLocalization`, `AddListener(UnityAction<int>)`. Used by the main Settings page (`SettingsMenu._languageCarousel`).
- `NavGroup`: `AddNavigatable`, `SelectElement`, `Jump`; colour-button hooks `AddOnYellowListenerAndKey(UnityAction, key)` etc.
- `LocalizeText.SetTextDirectly(string)` sets text without a localization key.

## Main menu

- `RebirthClient.Menu.MainMenu.MainMenu`: sub menus as CanvasGroups (`_mainSubMenu`, `_playSubMenu`, ...) of `AsyncButtonNavigatable`s; `PageManager` for full pages. The full Settings page is `RebirthClient.Menu.SettingsMenu.SettingsMenu` (tabs: general, audio, graphics, account, credits).

## Windows build: identical code folding (crash at boot)

The Windows GameAssembly.dll merges identical functions. `PanelMenu.OnInitialize` (and `OnRefresh`) are empty and share one address with 1,621 other methods (stream Flush, TLS callbacks...). A Harmony patch on one of them detours all of them, and the game dies at boot with "Fatal error in GC: SuspendThread loop failed". The Linux build doesn't fold them, so it only shows on Windows/Proton.

Before patching a method, check that it has its own address in the Windows build: load GameAssembly.dll + global-metadata.dat with LibCpp2IL (in `BepInEx/core`) and look up `LibCpp2IlMain.MethodsByPtr[method.MethodPointer].Count`. Current patch targets all have count 1, except `PlayerPanel.Update` (shared with `UpdateDisconnected`) and `AsyncButtonNavigatable.OnSubmit` (shared with a compiler-generated base call), which are harmless.

## Text boxes

`RebirthClient.Common.Menu.Settings.TextField : FieldNavigatable` wraps a `TMP_InputField`. None in Settings; the main menu scene has ten (`AccountSettingsMenu`, `ForgotPasswordScreen`), each a plain box: `SelectionOutline`, `TextArea/Placeholder`, `TextArea/Text`. From the Windows machine code:

- `Awake` adds its own listeners to the input field's onSelect, onEndEdit and onDeselect, so clearing those events on an inactive copy only drops the original page's handlers.
- `StartEditing` makes the field its NavGroup's navigation override (menu input goes to the field until `StopEditing`). `HandleInput` ignores the player using the keyboard; on other devices one button stops editing and left/right move the caret.
- The `PageManager` (navbar hiding) comes from `GetComponentInParent`, null-checked.

`TextEntryDialog` isn't used: it takes C# callbacks, which need class injection.
