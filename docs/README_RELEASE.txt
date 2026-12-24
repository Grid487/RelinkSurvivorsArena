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
   party members.

Load order does not matter. It works beside Chaos++ Skyfarer Arena and Playable Bosses.


UPDATE AND UNINSTALL
--------------------
Update:    replace the files. Your progress is in survivors.profile.json, which is not in the zip. If you changed
           survivors.config.json, keep a copy.
           When a newer version is out, the F4 menu in town shows a notice. Select it to open the mod's Nexus page.
Uninstall: disable the mod in Reloaded-II, or delete the folder gbfr.chaos.survivors. Deleting it also deletes your
           Survivors progress. No game files are changed.


HOW A RUN WORKS
---------------
- Fight as usual with your own characters, weapons, sigils and skills. Your spells cast themselves.
- Collect XP to level up and pick one of three cards. You can hold 6 attacks and 6 passives.
- Take an attack to Lv 5 with its catalyst passive to evolve it. F4 shows every catalyst.
- A boss arrives every four minutes, from 4:00 to 28:00. Survive to 30:00 to win.
- Chests drop from bosses and every 90 seconds.
- Four difficulties: Standard, Very Hard, Insanity and Ultimate. Clearing one opens the next. Harder ones have
  tougher enemies, more XP and gold, and more frequent shops.
- Shops appear in the arena for 30 seconds. Walk up to them (times on Standard):
    Sierokarte  from 2:00, every 2 minutes   Runes, for real Rupies
    Historiath  from 3:00, every 2 minutes   Skill Masteries for each hero, for real MSP
    Rolan       at 15:00, then by chance     rolls bonuses for attacks and passives, for real Transmarvel Vouchers
    Altar       6:30, 14:30 and 22:15        bet run gold
  Historiath, the altars and Rolan first have to be unlocked by playing.
- When you meet the condition of an unlock, a number badge appears in the F4 menu in town. Open the Unlocks tab and press
  UNLOCK to claim it. It does not open by itself.
- Gold you bring home buys permanent upgrades in town.


CONTROLS
--------
Level-up cards     Numpad 1-3 (Num Lock on) or click. Numpad 4 rerolls.
F4 in a run        Pause and see your build
F4 in town         Shop, Exchange, spell and hero lists, Unlocks, Music
F3                 Performance numbers
F5                 Training menu, only beside Sir Barrold. Everything is free and forgotten afterwards, except on the
                   red Save tab, where Reset Progress erases your Survivors progress.
Menus              Mouse, keyboard or controller. The keys are shown at the bottom of each menu.


SAVE
----
Survivors keeps its own progress in survivors.profile.json in the mod folder. These parts use your real Relink save:
- Runes cost Rupies, Skill Masteries cost MSP, and Rolan's rolls cost Transmarvel Vouchers.
- The Exchange tab turns Survivors gold into Rupies, MSP and materials.
The quest itself gives no Relink rewards. Back up your save before you install.
Steam saves are usually in %LOCALAPPDATA%\GBFR\Saved\SaveGames


SETTINGS (survivors.config.json, with the game closed)
------------------------------------------------------
DurationSeconds           1800   run length, 60 to 1800
EnemyLimit                300    enemies at once, 4 to 300. Lower it if the game runs slowly.
BossLimit                 12     bosses at once, 1 to 12
Seed                      null   a whole number repeats the same run
BlockGameInputInMenus     true   keeps the game from reacting while a Survivors menu is open
EnableProgressionUnlocks  true   false opens every unlock and difficulty from the start
DeveloperTools            false  true adds the tools the mod was made with: F6, F7 and Max Progress
CheckForUpdates           true   false turns the update notice off
UpdateManifestUrl                where the update notice reads the newest version number

With CheckForUpdates on, the mod makes one internet request each time the game starts: it reads a small version file from
GitHub. It sends only the mod's name and version; like any website, GitHub also sees your IP address. Nothing is
downloaded or installed.


PROBLEMS
--------
Send survivors.log from the mod folder, and say which mods were enabled and what happened. The log is overwritten at
each launch, so copy it first.
- Quest missing: is "Lightning Strikes Twice" cleared, GBFR Mod Manager enabled, and the game version 2.1.1?
- Nothing happens in the arena: the mod only runs in an offline session.
- Number keys do nothing on the level-up screen: use the numpad with Num Lock on, or click.
