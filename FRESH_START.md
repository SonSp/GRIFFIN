# GRIFFIN — `fresh-start` Mode

This branch adds an opt-in **fresh-start progression mode** on top of upstream [`jhon1466/GRIFFIN`](https://github.com/jhon1466/GRIFFIN), while keeping `main` clean and unmodified for easy upstream syncing.

When `GRIFFIN_FRESH_START=1` is not set, server behavior remains identical to upstream.

---

## Features (when `GRIFFIN_FRESH_START=1`)

1. **Post-Tutorial Fresh Account Start**
   - Keeps forced overlay tutorials marked finished (`TutorialHandler`) and skips legacy onboarding presentation popups (`PptHandler`) so the client never freezes.
   - Replaces the hardcoded Lv.60 endgame login template and `123456789` / `12208280` resource giveaways with configurable fresh-start defaults (default: Lv.6 Female Commander, `1-5` / `BH-1-1` handoff point, starter dolls `1017` / `1001` / `1008` at grade `0`).

2. **1x Commander Level Progression**
   - Persists commander level & exp via `IAccountStateService` (`PlayerLevelService`).
   - Routes `Item 200` (Commander EXP) grants and stage clear EXP (`StageData.Exp`) through `RewardService` using `PlayerLevelData` (1x official curve), issuing `SC_LevelUp` and level-up stamina rewards, and enforcing `gun_level` / `weapon_level` caps.

3. **Dynamic Feature Unlocks & Safety Locks**
   - Evaluates `UnlockData` conditions against the account's actual level and cleared stages (`SystemUnlockService`), pushing `SC_SystemUnlock` / `SC_SystemUnlocks` on progression.
   - Locks unimplemented features (Guild `19000`, PvP `14000..14501`, `32001`) so clicking them shows a lock prompt instead of hanging the UI.
   - Locks Battlepass (`29101..29104`) until story `2-2` (`10202`) is cleared.

4. **Clean Inventory & Progression Baselines**
   - Removes default full-catalog giveaways for remoulding plugins (`PluginInventory`), core chips (`SupportChips`), base chips (`SupportBaseChips`), collection indices (`IndexHandler`), outfit collection (`OutfitCollectionHandler`), and 3D lobby backgrounds (`AchievementService`).
   - Resets activity-layer / lobby level (`LobbyProgressService`) to `Lv.1` (`0` base exp).
   - Cleans ghost red dots from locked daily quests (`DailyQuestProgressService`), Ppt guides (`PptHandler`), `SystemUnlockRead` persistence (`SystemHandler`), and static notices (`Gf2Controller`).

5. **Local Simulated Recharge & Month Card**
   - Handles `/weixin/create_order_qr` and `/alipay/create_order_qr` (`SimulatedPayExtensions`), resolving `StorePayData` -> `StoreGoodData`, enforcing purchase limits, granting items live, pushing `SC_StoreHistoryUp` + `SC_DropCollect` + `SC_StoreBuy` ("Obtained" popup).
   - Persists and activates `MonthCardData` (`MonthCardService`), granting immediate rewards and daily login rewards.

---

## Environment Variables

| Variable | Default | Description |
|---|---|---|
| `GRIFFIN_FRESH_START` | `0` | Set to `1` to enable fresh-start mode |
| `GRIFFIN_AUTO_PROVISION` | `1` | Recommended `0` to disable automatic full-item seeding |
| `GRIFFIN_INITIAL_LEVEL` | `6` | Starting commander level (`1..60`) |
| `GRIFFIN_INITIAL_SEX` | `Female` | Starting commander gender (`Male` / `Female`) |
| `GRIFFIN_INITIAL_NAME` | `指挥官` | Default commander name |
| `GRIFFIN_INITIAL_GUNS` | `1017,1001,1008` | Comma-separated starter `GunData` IDs |

---

## Syncing with Upstream

```bash
git fetch upstream
git checkout fresh-start
git rebase upstream/main
dotnet build Griffin/Griffin.csproj -c Release
```
