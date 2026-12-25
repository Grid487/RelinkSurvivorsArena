CHAOS++ SURVIVORS 1.0.0  (Nexus page: Relink Survivors Arena)
=============================================================
A 30-minute survival quest for Granblue Fantasy: Relink 2.1.1 on PC.
OFFLINE ONLY. Disable the mod in Reloaded-II before you play online.


REQUIREMENTS
------------
- Granblue Fantasy: Relink 2.1.1. On any other version the mod stays off and says so in survivors.log.
- Reloaded-II
- Reloaded.SharedLib.Hooks (Reloaded-II downloads it)
- GBFR Mod Manager (gbfrelink.utility.manager) 2.1.0
- The quest "Lightning Strikes Twice" cleared. It unlocks this one.


INSTALL
-------
1. Back up your save (see SAVE below).
2. Close the game. Drag the zip onto the Reloaded-II window, or extract the folder gbfr.chaos.survivors into
   Reloaded-II's Mods folder.
3. In Reloaded-II, enable Chaos++ Survivors for Granblue Fantasy: Relink.
4. Start the game from Reloaded-II and stay offline.
5. At the Quest Counter, choose Chaos++ > Chaos++ Survivors, then pick a difficulty. Go alone or with up to three
   AI party members.

Load order does not matter. It works beside Chaos++ Skyfarer Arena and Playable Bosses.


UPDATE AND UNINSTALL
--------------------
Update:    replace the files. Your progress is in survivors.profile.json, which is not in the zip. If you changed
           survivors.config.json, keep a copy.
           When a newer version is out, a badge appears on the Chaos++ Survivors row in the ESC Main Menu and the
           town menu shows a notice. Select the notice to open the mod's Nexus page
           (https://www.nexusmods.com/granbluefantasyrelink/mods/932).
Uninstall: disable the mod in Reloaded-II, or delete the folder gbfr.chaos.survivors. Deleting it also deletes your
           Survivors progress. No game files are changed.


HOW A RUN WORKS
---------------
- Fight as usual with your own characters, weapons, sigils and skills. Your spells cast themselves.
- Collect XP to level up and pick one of three cards. You can hold 6 attacks (from 16) and 6 passives (from 13).
- Take an attack to Lv 5 with its catalyst passive to evolve it. F4 shows every catalyst. Two evolved attacks can
  fuse into Proto Bahamut, which can then evolve into Transcendent Blue.
- A boss arrives every four minutes, from 4:00 to 28:00 (7 bosses per run, each with a cut-in). Survive to 30:00 to
  win.
- Chests drop from bosses, every 90 seconds (every 45 seconds in Hyper mode), and from field events.
- Four difficulties: Standard, Very Hard, Insanity and Ultimate. Clearing one opens the next (Hyper clears count too).
  Harder ones have tougher enemies, more XP and gold, and faster, better-stocked shops.
- Hyper mode: choose it on the difficulty screen for a 15-minute run at twice the pace. A boss arrives every 2 minutes,
  chests drop every 45 seconds, shops come more often and stay 20 seconds, enemies keep full HP, deal +15% damage and
  attack faster, and you earn 2x XP and 1.5x gold.
- Shops appear in the arena for 30 seconds (20 seconds in Hyper mode). Walk up to them (times on Standard):
    Sierokarte  from 2:00, every 2 minutes   13 Runes (up to 5 stars), for real Rupies
    Historiath  from 3:00, every 2 minutes   Skill Masteries (3 per hero, 3 tiers each, all 29 heroes plus a fallback
                                             set for modded playable bosses), for real MSP
    Rolan       at 15:00, then by chance     promotes maxed passives to EX and rolls bonuses (C to S++) for passives
                                             and evolved attacks, for real Transmarvel Vouchers
  Each shop also has a visit timer once opened. Higher difficulties bring shops more often with higher purchase limits.
- Altars of Fortune appear for 25 seconds at 6:30, 14:30 and 22:15 (half those times in Hyper mode) to bet run gold.
  Historiath, the altars and Rolan first have to be unlocked by playing.
- There are 24 unlocks to earn. When you meet an unlock condition, a badge appears on the Chaos++ Survivors row in the
  ESC Main Menu and a number badge appears on the Unlocks tab. Open Unlocks and press UNLOCK to claim it. It does not
  open by itself.
- Gold you bring home buys 12 permanent upgrades in town, or trades for Rupies, MSP and materials in the Exchange tab.
- Hold a movement direction through a level-up, chest or shop menu and your hero keeps running when the menu closes.


CONTROLS
--------
Level-up cards     Numpad 1-3 (Num Lock on) or click. Numpad 4 or click rerolls.
Town menu          Open the "Chaos++ Survivors" row in the ESC Main Menu in Folca or Seedhollow, or press F4.
                   Contains Shop, Exchange, spell and hero lists, Unlocks and Music (22 tracks). A badge on the ESC
                   row shows a claimable unlock or an update. Right-click closes the menu back to the ESC Main Menu
                   only when opened from that row (not when opened with F4).
F4 in a run        Pause and see your build, with every evolution
F3 in a run        Performance numbers
F5                 Training menu, only beside Sir Barrold. Everything is free and forgotten afterwards, except on the
                   red Save tab, where Reset Progress erases your Survivors progress (it asks first).
Menus              Most menus work with mouse, keyboard or controller and show their keys at the bottom. Level-up
                   cards use Numpad 1-4 or mouse click, and wager altars accept with F or mouse click.


SAVE
----
Survivors keeps its own progress in survivors.profile.json in the mod folder. These parts use your real Relink save:
- Runes cost Rupies, Skill Masteries cost MSP, and Rolan's upgrades and rolls cost Transmarvel Vouchers.
- The Exchange tab turns Survivors gold into Rupies, MSP and materials.
The quest itself gives no Relink rewards. Back up your save before you install.
Steam saves are usually in %LOCALAPPDATA%\GBFR\Saved\SaveGames


SETTINGS (survivors.config.json, with the game closed)
------------------------------------------------------
DurationSeconds           1800   run length, 60 to 1800 (Hyper mode halves this)
EnemyLimit                300    enemies at once, 4 to 300. Lower it if the game runs slowly.
BossLimit                 12     bosses at once, 1 to 12
Seed                      null   a whole number repeats the same run
BlockGameInputInMenus     true   keeps the game from reacting while a Survivors menu is open; also needed for the
                                 ESC Main Menu row
EnableProgressionUnlocks  true   false opens every unlock and difficulty from the start
DeveloperTools            false  true adds the tools the mod was made with: F6, F7 and Max Progress
CheckForUpdates           true   false turns the update notice off
UpdateManifestUrl                where the update notice reads the newest version number

With CheckForUpdates on, the mod makes one internet request each time the game starts: it reads a small version file
from GitHub. It sends only the mod's name and version; like any website, GitHub also sees your IP address. Nothing is
downloaded or installed.


PROBLEMS
--------
Send survivors.log from the mod folder, and say which mods were enabled and what happened. The log is overwritten at
each launch, so copy it first.
- Quest missing: is "Lightning Strikes Twice" cleared, GBFR Mod Manager enabled, and the game version 2.1.1?
- Nothing happens in the arena: the mod only runs in an offline session.
- Number keys do nothing on the level-up screen: use the numpad with Num Lock on, or click.
- Chaos++ Survivors row missing from the ESC Main Menu: check that you are offline in Folca or Seedhollow and that
  BlockGameInputInMenus is true.
