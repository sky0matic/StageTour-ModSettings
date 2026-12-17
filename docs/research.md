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
