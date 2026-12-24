# Hometown Store Access

An accessibility mod for **Hometown Store** (the Steam demo by Circle Cat). It lets you play the
whole game with a screen reader, the keyboard or a controller: menus, dialog, tooltips, the shop
floor, building, stocking shelves, customers, the town map, shops, the day summary and everything in
between are spoken. Sound cues help you find your way on the shop floor and the map.

Speech goes through [Prism](https://github.com/ethindp/prism), so it works with NVDA, JAWS, ZDSR and
other screen readers, and falls back to Windows speech (OneCore or SAPI) when no screen reader runs.

- Game version tested: Hometown Store Demo 0.8.2 (Steam app 4643920). For game version 0.8.1, use
  version 1.5.8 of the mod; for 0.7.12, use version 1.5.4.
- Mod loader: [BepInEx](https://github.com/BepInEx/BepInEx) 5.4.23.6 (installed for you)
- Languages: English, Thai, Japanese, Indonesian and Traditional Chinese for both the mod and the
  game, and any other language through translation files ([how to translate](docs/TRANSLATING.md))
- Complete player manuals (offline HTML, screen-reader friendly): [English manual](docs/manual-en.html) | [คู่มือภาษาไทย (Thai manual)](docs/manual-th.html)

## Contents

- [Install](#install)
- [Getting started](#getting-started)
- [Keys](#keys)
- [Categories](#categories)
- [Shop floor scanner](#shop-floor-scanner)
- [Message history](#message-history)
- [Sound cues](#sound-cues)
- [Steam achievements](#steam-achievements)
- [Mod settings](#mod-settings)
- [Languages and translation](#languages-and-translation)
- [Troubleshooting](#troubleshooting)
- [Building from source](#building-from-source)
- [License](#license)

## Install

### With the installer (recommended)

1. Download `HometownStoreAccessInstaller.exe` from the
   [latest release](https://github.com/wightfall/HometownStoreAccess/releases/latest).
2. Close the game and run the installer. It finds the game through Steam. If it cannot, type or
   browse to the game folder (the folder with `HometownStore.exe`).
3. Choose the installer language in the first box. Two check boxes decide what happens after
   installing:
   - **Start the game after installing or updating**
   - **Start the game and the mod in the installer language**: sets the game's language and the
     mod's language to the language you chose for the installer.
4. Press **Install**. When the mod is already there it says **Update** (an older version is
   installed), **Reinstall** (the same version) or **Install older version** (the installed mod is
   newer than this installer; it asks first).

The installer opens on its read-only status box: the game folder, the installed version (read from
the mod's DLL) and what the main button does ("This installer updates it to version 1.5.10."). Beside
it, the read-only **What's new in version 1.5.10** box lists this version's release notes; when the
installer updates an older version, it opens on that box instead. You can also press **Open game
folder**, and every control has an Alt+letter shortcut (Alt+I Install/Update, Alt+B Browse, Alt+U
Uninstall, Alt+C Check for updates, Alt+O Open game folder, Alt+X Close, Alt+L Language, Alt+F Game
folder, and Alt+S/G/R for the check boxes).

The installer works offline, as the mod is built in. It installs BepInEx only when it is missing,
puts back single BepInEx files that are gone, and never touches other BepInEx mods. It needs no
administrator rights, as Steam lets every user write to its library. If a folder is protected anyway,
it offers to try again as administrator, and then lets the game write its settings, its log, and the
mod's translations there: without that, the mod loader stops as the game starts and there is no speech.
**Reinstall** also repairs settings files marked read-only, which have the same effect.

**Updates:** when the installer starts, it asks GitHub whether there is a version newer than both the
installed mod and this installer. If there is, it
shows a window with what's new, one line per row in a read-only text box, and asks **Yes** or
**No**. Yes downloads the new installer and starts it. You can also press **Check for updates**.

**Uninstall:** press **Uninstall**. Your settings and your own translation files are kept for a later
reinstall. Tick **When uninstalling, also remove BepInEx** to remove BepInEx and everything in it as
well. The installer only offers this when no other mods need BepInEx. If another program has one of
the files open (a virus scanner, or an editor with a log open), everything else is still removed and
the installer says so: close that program and press Uninstall again.

Command line, for scripts:

```
HometownStoreAccessInstaller.exe [/install | /uninstall] [/removebepinex] [/launch] [/gamelang] [/quiet] [/lang:th] [/help] ["game folder"]
```

`/launch` starts the game afterwards. `/gamelang` makes the game and mod use the `/lang` language.
`/quiet` shows no message boxes. `/help` or `/?` prints usage. The exit code is 0 on success (6 for
invalid flags).

### By hand

1. Download `HometownStoreAccess-<version>.zip` from the release page.
2. Extract everything into the game folder, so that `winhttp.dll` sits next to `HometownStore.exe`.
   To find the folder in Steam: right-click Hometown Store Demo, then Manage, then Browse local files.
3. Start the game. The first start takes a little longer while BepInEx sets itself up.

## Getting started

Start the game from Steam. When the mod has loaded you hear "Hometown Store Access loaded. Press F1
for help." The mod skips the game's logo intro, so the main menu follows a moment later (turn this
off with **Skip the logo intro and shorten the loading fade** in the settings).

- **F1** tells you the keys for the screen you are on.
- **Shift+F1** opens the key list: every key the mod uses, by section, one line at a time. It also
  has a section where you can listen to each sound cue. Each section starts with a heading of its
  own (for example "Actions, 2 items, heading"): Page Up and Page Down jump to the headings, and
  Down reads the first line of the section.
- **F5** opens the mod settings.
- **With a controller**, Back tells you the buttons for the screen you are on, holding Back opens
  the key list, and holding Start opens the mod settings. See [Controller](#controller).

A new game starts with a letter: first choose whether you want the tutorial, then press Enter on
**Open the letter**, read it with the arrow keys, and press Enter on the letter to go on. The game's own
tutorial runs on the first day. Grandma's instructions stand in a small note box while the game goes
on around it. The mod reads each line as it appears, and **Enter** (A on a controller; Space too, as
in the game) goes to the next one, also while build mode, a shelf or the map is open. On the last
line, the one that says what to do, Enter works as usual again, and the mod adds a key hint for the
step, naming the controller's buttons while you play with a controller. Press **J** (Ctrl+J in
lists), or hold the right trigger, to hear the line and the hint again. The list of buildings to
place is read as names ("Cashier, done, Wooden storage"), the ones you have placed said as done. You
can save once the tutorial is over.

## Keys

In lists and menus, typing a letter jumps to the next item that starts with it. That is why the
mod's letter commands need **Ctrl** while a list is open: for example Ctrl+I for details and Ctrl+R
to repeat. On the shop floor and in walk mode, letters work without Ctrl.

### Everywhere

| Key | Action |
| --- | --- |
| Up, Down | Move through items |
| Left, Right | Change a value (sliders, choices, amounts), or move |
| Enter | Activate |
| Shift+Enter | Alternative action (for example sell one, or move half a stack) |
| Ctrl+Enter | Third action (for example move one item) |
| Page Up, Page Down / Tab, Shift+Tab | Heading of the previous or next section |
| Home, End | First or last item |
| Letters | Jump to the next item starting with that letter |
| Ctrl+Up, Ctrl+Down | Previous or next category, on screens with categories (see [Categories](#categories)) |
| Ctrl+I | Details about the focused item (tooltip, prices, contents) |
| Ctrl+R | Repeat the last message |
| Ctrl+Shift+R | Read the whole screen |
| F1 | Keys for this screen |
| Shift+F1 | Key list and sound cue preview |
| F5 | Mod settings |
| Escape | Back, close, or open the pause menu, as in the game. In a text box, Escape only stops editing. |
| Left, Right, Home, End (in a text box) | Move the cursor and read the character there, or "end of text" |

A list with more than one section starts each named section with a heading line of its own, such as
"Basket, 3 items, heading": the main menu, the options, the map, the shops, shelves, the credits, the
key list and the mod settings all have them. Page Up and Page Down (or Tab) land on the heading, so
you hear the section's name alone, and Down goes on to its entries, which are read without the
section name in front of them. When you come into a section another way (a letter, End, Up from the
next section, or a screen that opens), its name is said in front of the entry. A screen opens on its
first entry, not on a heading (the key list and the mod settings open on their first heading). A list
with only one section has no heading, and a conversation has none, so Enter still picks the first
reply. Enter on a heading only reads it again, and letters skip headings.
When an entry goes away (goods moved, a basket line removed), the focus goes to the nearest entry in
the same section and you hear it.

At the end of a list, Down goes round to the first item with the wrap sound, and Page Down in the
last section goes to the first section. To stop at the ends instead (with the edge sound), turn off
**Wrap around at the ends of lists** in the mod settings. This also applies to Left and Right on a
choice such as the game language or a category, to Ctrl+Up and Ctrl+Down on categories (and on the
event journal's two views), and to Up and Down in the shop floor scanner; Enter always goes on to the
next value. A letter always searches the whole list: when it goes round the end you hear the wrap
sound. At the ends of the game's sliders (the volumes in Options) you hear the edge sound.

### Main menu and options

The main menu has two sections: Continue, New game, Load game and Exit; then, with Page Down, the
heading "Settings and more", followed by the game language, Options, Credits, Discord and the music
switch. On Game language, Left and Right
switch the language at once and Enter goes on to the next one. Continue, New game and loading a save
say "Loading" as soon as you press Enter.

Two buttons act at once, without asking, and say so when you reach them: Exit closes the game, and
New game starts a new one whose autosave, from its second day, replaces the game that Continue loads.
To keep your current game, save it under its own name first (pause menu, Save).

Credits are in sections, as the game shows them: Developed by, Core team, Collaborators, Testers
and Special thanks. Page Down goes from one heading to the next.

Options (the pause menu in the game) has the sections General (full screen, show info, game
language), Sound (overall, music and effects volume), Game (save, back to the main menu, quit; only
in the game) and About (the version).

When you save under a name that is already taken (an empty name means "Save Game"), the game warns
that the save will be overwritten, and you hear the warning. Pressing Confirm again overwrites that
save; Cancel keeps it. Changing the name, or opening the name box again, starts over, so the game
always warns before it overwrites a save. (In the game itself the warning stays armed after Cancel,
and the next Confirm overwrites without one; the mod fixes that.)

Manual saves, autosaves, deletions, and any save/rename/delete/load failures (including invalid file
names or disk errors) are announced in every language, queued so the refreshed save list never cuts
them off. Turn off autosave notices with **Autosave notices** in the mod settings; manual saves and
failures are always announced.

### Message history keys

| Key | Action |
| --- | --- |
| Comma, Period | Older, newer message in the current category |
| Shift+Comma, Shift+Period | First, last message |
| Left bracket, Right bracket | Previous, next category |
| Shift+Left bracket, Shift+Right bracket | First, last category |

These keys work while you play. The main menu, the pause menu, the save screen and the mod's own
screens (key list, settings) are not recorded, and there the keys do nothing.

### In the game

Hold Ctrl while a list is open.

| Key | Action |
| --- | --- |
| C | Money |
| T | Day, phase and time (travel points in the evening), money, shop level and weather |
| P | Pause or resume while the shop is open |
| 1, 2, 3 | Normal, double, fast game speed |
| N | Next phase: open the shop or go to the map; on the map, back to the shop. End of the day is an entry of the map. |
| B | Build mode; B again closes it (not while the map is up) |
| K | Customers in the shop and what they are doing |
| J | Current goal or tutorial step |
| G | Everything in storage |
| S | Shelves with empty slots, and the goods at hand for them |

Two keys of the game itself work without Ctrl, also while a list is open:

| Key | Action |
| --- | --- |
| F3 | Hide or show the game's HUD (announced when hidden or restored) |
| Double-tap Alt | Toggle the game's "Always show info" overlay (announced as on or off) |

While the key list (Shift+F1) or the mod settings (F5) are open, the shop's time stands still. It goes on
at the same speed when you close them, or stays paused if you had paused it.

S (the restock check) goes through the shelves with an empty slot, as the floor goes, and says what a
sighted player sees at a glance: where each one stands, how many of its slots are empty, the goods of
a locked slot that sold out, and the goods in storage or on the delivery truck that it can hold
("Wooden half-shelf, cell 2 of 12, 2 of 4 slots empty, sold out: Instant noodles, at hand: Instant
noodles: 5, Bread: 10"). It works on the map and in shops too (Ctrl+S), to plan the evening's
shopping. To walk to those shelves, use the scanner's Shelves with room category.

Each morning the game picks the day's weather: clear, rain or fog, light, moderate or heavy (since
game version 0.8.1 an event can change it too). It is
only a picture on the screen, so the mod says when it starts, changes or stops ("Weather: heavy
rain"), and T says it at any time. A save that loads with rain or fog says it too; clear weather
is said only when it follows rain or fog. To keep quiet about it, turn off **Weather (rain and fog)**
in the mod settings (T still says it). The developers' devlog for version 0.7.12 calls the weather
"still in testing".

While the shop is open, the screen's word for the time of day changes with its picture and the sky:
Morning, then Daylight after the first 15% of the day, then Evening at 90%, shortly before closing
time. The mod says the new word when it changes ("Evening"), and T says it at any time. To keep
quiet about it, turn off **Time of day while the shop is open** in the mod settings.

When an event upgrades your shop, the game does it as the day's summary opens (since version
0.7.12; agreeing to it only books it). You hear "Your shop grew to level 2" then, before the summary:
every building goes back into your blueprints, to be placed again in the bigger shop.

Many events in the demo have no name in any language (the game's event journal shows an empty
title). The mod names them after what they ask for: the place they send you to ("Event at
Temple"), else the goods or buildings they need ("Event: Paper"), else the shop level. The game
strikes a task through when it is done; the mod says "done" after it, in J and in the event
journal. When every task is done the event ends quietly, as in the game: what it leads to may come
later (another day, or a customer in the shop).

### Shop floor

| Key | Action |
| --- | --- |
| Left, Right | Walk one cell. A tick sounds for each step, lower in the back room. |
| Up, Down | Previous or next thing in the scanner category |
| Ctrl+Up, Ctrl+Down | Change the scanner category |
| Ctrl+Left, Ctrl+Right | Jump to the previous or next building |
| Page Up, Page Down | In a shop with two floors (shop levels 3 to 5), the upper row (the back room) or the lower row (the shop floor); the row is said first |
| Home, End | The two ends of the shop |
| Enter | Open what is under the cursor: shelf, storage, machine, cashier, or the delivery truck at the far left |
| I | Full details of the cell; after the scanner went to a customer or an employee, that person first |
| Tab | Switch to the toolbar (the game's on-screen buttons) |

From shop level 3 the back room is upstairs: a row of its own above the shop floor, with the stairs
between them at the ends of the rows ("Stairs", where nothing can be built). Storage and machines go
on the back-room row, so while placing one, Page Up takes it upstairs. Customers stay on the shop
floor: on the back-room row, K adds "Shop floor" to where each customer is.

Walking onto a shelf reads every stack on it (a wooden shelf has 8 slots, so up to 8 kinds of
goods), and walking onto storage says how full it is and what is in it. All storage buildings
share one storage, so each one reads the same goods. A machine says its recipe, "working" while it
makes a batch, and what its input and output hold, which its picture shows filling up. The delivery
truck also lists everything it carries.

When the truck comes with goods you hear "Delivery truck arrived with" and what it brings. It comes
every morning, and also whenever it holds goods and the map is closed: goods you buy on the map in
the evening are in the truck in front of your shop as soon as you close the map, as the game shows
it (the game's tutorial says they come the next morning, but the game itself sends the truck at
once).

### Build mode (B)

| Key | Action |
| --- | --- |
| Up, Down | Choose a building from your blueprints |
| Ctrl+Up, Ctrl+Down | Show one kind of building: shelves, storage, machines, cashiers, decorations |
| Enter | Start placing it |
| Shift+Enter | Sell one |
| Ctrl+I | Details: size, value, upkeep, what it holds, and its category (the colour of its card in the game) |
| Left, Right (while placing) | Move it. You hear whether it fits and what blocks it. |
| Enter, Escape (while placing) | Place it, or cancel. On a controller, Start cancels too, as B does. |
| Tab | Switch between the blueprint list and the floor |
| Enter (on the floor) | Lift a building to move it |
| Delete, Backspace (on the floor) | Put a building back into your blueprints |
| M (Ctrl+M in the list) | Toggle move mode |
| B (Ctrl+B in the list) | Close build mode (the Close item in the tools section does the same) |

The mouse works as well: once you move it, the building follows it and a click places it; the arrow
keys take over again when you press one.

A save can hold two buildings on the same spot, or one outside the shop. The game would lose one of
them, with its goods. The mod moves it to the nearest free place as the save loads. When there is no
room, it goes back into your blueprints and its goods into the storage (or onto the delivery truck,
when the storage is full), and you hear which one.

When no blueprint is left, also right after you place or sell the last one, the list has the game's
own warning where the blueprints were ("You don't have any buildings available").

### Shelves, storage, cashier and delivery truck

Each has two lists: the building's items and your storage (or the delivery truck). Tab jumps
between them. Enter moves the whole stack to the other side, Shift+Enter moves half and Ctrl+Enter
moves one. Ctrl+I describes an item: price, how it stacks, and which shelves it fits on. The
actions section has the move-everything buttons, which say what they moved ("Moved to Wooden
half-shelf: Candy: 22"), and Close. When the goods belong to more than one category, Ctrl+Up and Ctrl+Down (or
the Category item at the top) show one category at a time.

On a shelf opened with the storage or the truck, each slot is followed by its lock, a check box
("Lock slot to Candy, not checked, check box"), as the game shows a lock button on each slot. Enter locks the
slot to its kind of goods: it stays on the shelf when it sells out or you take the goods away
("Candy: 0"), and moving everything from the storage fills it with the same goods again. Unlocking
an empty slot removes it. On the shop floor such a slot is said as "Candy: 0, slot locked", and Enter
on it in the list says "empty", as the game does nothing with it.

Enter on a cashier opens its looks. The game shows them only as pictures, so the mod names them:
plain ones in your language (Default, Cat, Frozen), the others by their own names.

I on the shop floor, and Ctrl+I in build mode, describe a building like the game's tooltip: name,
description, size, value, and what a shelf holds.

The Customers panel lists your regular customers. Since game version 0.7.12 it also has pages: Page
Down goes to them, Customer groups and Employees, and Enter shows a page. Each employee shows what
they carry and a Working toggle (when no employees are unlocked yet, the page says so). On the shop floor,
employees appear in the **Employees** and **Everything** scanner categories with their state and
carried items, and employee activity (starting work, restocking, returning leftovers, going home) is
announced live (toggle with **Employee activity** in F5). Ctrl+I on a customer also says how many
looks the page shows them in, one picture each ("Looks: 4"). The page shows the looks a customer
starts with: new looks from a reward are not added to it.

The character collection says each character's number, so the ones not met yet ("Character 3: not
met yet") can be told apart. Game bug: in the demo the collection's entries have no pictures, so the
game never marked anyone as met and the book stayed empty for everyone. The mod marks a character as
met when a conversation shows them, as the game meant, and the save keeps it. A character the game
has no name for is named the way the conversations call them.

### Machines

Choose a recipe (the list opens on the recipe the machine uses now), set the daily amount with
Left and Right on Daily limit (hold Shift for ten, or use the game's Minus 10 and Plus 10 buttons
right below it), and move ingredients from storage into the input. Finished goods
appear in the output. Move them to storage with Enter. As the recipe card in the game, the recipe
line and each change of the daily limit say the cost for the whole day (cost each time, times the
daily limit). A step past the recipe's own limit plays the edge sound and reads the game's warning
("Daily limit reached"). In the recipe list, each recipe also says the cost for a whole day at
its daily maximum, as its card does. On the shop floor a machine says "working" while it makes a
batch, and what its input and output hold.

### Dialog

Lines are read automatically. Enter continues. Choose a reply with Up and Down, then press Enter
(it does nothing for half a second after the replies appear, so one Enter too many chooses nothing);
each reply also says what it leads to when the game shows that. The conversation's other buttons are
at the end of the list, and Enter presses them:

- **Skip** goes straight to the replies, or ends the conversation when there are none.
- **Fast forward** makes the letters appear faster. The mod says whether it is on or off.
- **Auto** goes on to the next line by itself, and the mod says whether it is on or off. The game
  waits a second after the last letter, too short to listen to a line, so the mod makes it wait until
  the line has been said. Some screen readers, NVDA among them, cannot tell a program when they
  have finished speaking: for them the mod judges the time from the length of the line. If your
  voice is slower than that, leave Auto off and press Enter yourself.
- **Dialog log** opens on the newest line; Up reads the earlier ones, and Escape closes it.
- **Options**: after changing the language there, the line is read again in the new language.

A reward after a conversation is read as soon as it appears. If you press Enter before that, Enter
reads it, and the next Enter closes it. Some rewards are only pictures: new wishes are named, a new
customer says how many looks they come in ("Looks: 2", one picture each), and new looks for a
customer say how many there are ("New looks: 3"), as their pictures have no names.

The pictures the game shows without words are said before the line: who appears while someone
else is speaking (the narrator, say), who leaves, a character's new face (the college student smiling or
surprised, the otaku after his makeover and back), a picture that shakes (the game shakes it on a
strong reaction) and a story picture. When someone else is
speaking, they come with the character's name. The demo has no story pictures, but later versions
might. Turn these off with **Faces and story pictures in conversations** and **Shaking pictures in
conversations** in the settings.

| Key | Action |
| --- | --- |
| Backslash | The current line again |
| Shift+Backslash | The whole conversation so far, from its first line |

These two keys work only during a conversation. On a controller, hold the left trigger for the line.

### Town map (evening)

| Key | Action |
| --- | --- |
| Up, Down | Go through the places, with distance and compass direction from you |
| Enter | Details of a place, then its Travel button. Each trip costs one travel point. |
| Ctrl+W | Walk mode on or off |
| Arrows (walk mode) | Walk the roads step by step. Crossroads and places are announced, and a place has its own sound. |
| Enter (walk mode) | Visit the place you are standing on |
| I (walk mode) | Where you are and the nearest place |
| W (walk mode) | Leave walk mode |

Each place also says when it has an event from the event journal or is new, and a road sign says
when the area it leads to has such a place, like the game's markers on the map. (An event that asks
for money is marked only once you have that much, as the game does since version 0.7.12.) A place's details
also name its events ("Events here: Event at Temple").

End of the day finishes the evening. When you still have travel points, the game asks first (since
version 0.8.1): End of the day finishes it, and Cancel or Escape goes back to the map. The map
section at the end of the list has your travel points, the phase and your money (the map shows them
since game 0.7.12), what you bought today, End of the day, Close map and the map's own buttons
(customers, event journal, daily summary, settings, all stock). When customers told you during the
day that they could not find something (their "why don't you have...?" line in the message box), a
line after what you bought gathers it, the most asked for first ("Customers asked for, not found:
Stationery (3), Ice (1)"), and in the shops those goods say "asked for: 3". It counts again from
when the shop opens. Turn it off with **Goods customers asked for and did not find** in the mod
settings.

After a trip the focus is on the place you arrived at ("Temple, you are here"), also when you
close a shop or come into another area by a road sign. To go back into a shop, the lottery or the
vehicle shop after closing it (with its Close item or Escape), press Enter on the place again: its
button says **Go in again** and opens it without using a travel point, even with no points left.
This is how the game works at every place: going back into the place you are at is free, only
moving to another place costs a point.

Some places have no screen at all (the temple, the school, the village head's house, the farm and
others in the demo). The game opens nothing there, so you only hear that you arrived, and their
button is the game's own "Travel: 0", which opens nothing either. An event can still ask you to go
there: arriving is what completes that task.

A shop, the lottery and the vehicle shop always open at the top of their list, and so do shelves,
machines and the cashier's looks; only coming back from a popup inside them keeps your place.
When a place's details are open, Close map in the map section says **Close the place's details**;
after that it closes the map. Your own shop is only a marker on the map; you go back to it with End of the
day.

### Shops on the map

The screen has these sections, and Page Up and Page Down move between them:

- **Filters**: the Category item and the search box. Ctrl+Up and Ctrl+Down (or Left and Right on
  Category) step through: all products, all goods, each kind of goods, all buildings, and each kind
  of building. The game's own tabs follow, so a sighted helper sees the same list.
- **Goods** and **Buildings**: everything this place sells today, with price and stock ("sold out" when
  none is left). Right or Enter adds one to the basket, Left removes one, and holding Shift changes ten at
  a time. Ctrl+I describes an item: what customers pay and your profit, the shelves that hold it,
  and which of your own shelves (placed or not yet placed) do, as the game's list shows them. For a
  building it gives what the game's tooltip shows: size, value, slots for goods and what it holds.
- **Basket**: what you are buying (change amounts here too), the total and what money is left,
  then Check out and Close.

Buildings go straight to the list in build mode. The goods go into your delivery truck at once. When you close the map the truck is in front of your
shop with them, also in the evening, and you hear it arrive (see [Shop floor](#shop-floor)).

What a shop sells is chosen by the game: it changes from day to day (some goods are picked at
random, and the amounts too), and more goods appear as your shop level goes up. The mod lists
everything the shop has that day, even what the game's own list hides behind its tabs and filters.

### Controller

Xbox-compatible (XInput) controllers work directly. Other controllers work through Steam Input.

The mod says when you plug a controller in or out. While you play with the controller, what the mod
tells you names its buttons instead of keys: the tutorial hints, the help for each screen (Back),
the hints on items, and the prompts for placing a building and for starting the day. The key list
(hold Back) then has the controller section right after This screen. When you press a key on the keyboard, the mod
names the keyboard keys again, until you use the controller again. Ctrl, Shift, Alt, Insert, Caps
Lock and the number pad do not count, so your screen reader's keys (such as Ctrl to stop speech)
leave it as it is.

| Button | Action |
| --- | --- |
| D-pad, left stick | Arrow keys |
| A | Enter |
| X | Alternative action (Shift+Enter); hold for the third action (Ctrl+Enter): move one item, delete a save |
| Y | Details; hold to read the whole screen (Ctrl+Shift+R) |
| B | Back |
| LB, RB | Heading of the previous, next section; hold for the first, last item (Home, End) |
| Start | Pause menu, or cancel while placing a building; hold for the mod settings (F5) |
| Back | Help for this screen (F1); hold for the key list (Shift+F1) |
| Left trigger | Repeat; in a conversation, hold to hear the line again (Backslash) |
| Right trigger | Status (day and time); hold for the current goal or tutorial step (J) |
| Left stick click | Customers; on the map, walk mode (Ctrl+W); hold for the shelves with empty slots (S) |
| Right stick click | Pause or resume; hold for the next category of the message history (Right bracket) |
| Right stick up, down | Previous, next category (Ctrl+Up, Ctrl+Down) |
| Right stick left, right | Older, newer message (Comma, Period) |

On the shop floor, RB (like Tab) switches to the toolbar, the game's own buttons: the next phase
(open the shop, go to the map), build mode, the game speed, all stock, customers, the event journal
and the others. That is how you open build mode and move the day on with a controller. The event
journal and build mode say "new" while the game shows its mark for something new on them, until you
open them. Only typing (a save's name), the first and last message of the history and F3 need the
keyboard. Steps of ten (Shift with Left and Right) are the game's own Minus 10 and Plus 10 buttons,
listed below a machine's daily limit; in a shop with two floors, up and down
(the scanner) also take you to the other row.

The buttons with a second action on hold (X, Y, LB, RB, Start, Back, LT, RT, LS and RS) act when you
let go of them. Holding X a little too long on something without a third action plays the edge sound
instead of doing what A does.

## Categories

Screens with many kinds of things have categories. Ctrl+Up and Ctrl+Down change the category from
anywhere on the screen, and a **Category** item at the top of the list does the same with Left and
Right. The first choice always shows everything. After a change you hear the category and how many
entries it has, and the focus moves to the first one.

- **Shops on the map**: all products, goods, each kind of goods, buildings, each kind of building
- **Build mode**: shelves, storage, machines, cashiers, decorations
- **All stock** (the toolbar and map button; G only reads the storage aloud): each kind of goods
  (the list starts with the game's own lines: the total, the storage slots in use, and the goods
  waiting on the delivery truck; each product then says how many are in storage, on shelves and,
  when there are any, waiting for delivery; Ctrl+I also says which shelves hold it, and where)
- **Shelves, storage and the delivery truck**: each kind of goods
- **Event journal**: events in progress and finished events

A screen opens again with everything shown. On the shop floor, Ctrl+Up and Ctrl+Down change the
scanner category instead.

## Shop floor scanner

Up and Down on the shop floor walk the cursor straight to the previous or next thing of the
current category and say its name, then "n of m" when **Say position in lists** is on in the mod
settings, as lists do. In a shop with two floors they go as the screen reads: the
upper row from left to right, then the lower row, and the cursor moves to the thing's row, saying
the row first ("Shop floor") when it changes (with a controller, this is also the way to the other
row). Customers walk about, so in the Customers category they go in the order they came into the
shop, wherever they are now; when the one you were on has left, Down goes on with whoever came in
after them. In the other categories, a customer you went to who walks on does not make you skip
anything: the next step goes on from the cursor. Ctrl+Up and Ctrl+Down change the category:

- **Everything**
- **Shelves**
- **Shelves with room**: shelves with an empty slot (see S, the restock check)
- **Storage and machines**
- **Cashiers**
- **Decorations**
- **Customers**
- **Employees**: employees working on the shop floor, with their current activity and carried items
- **Free spots**: empty stretches of shop floor or back room, with their width, so you know where
  a new building fits
- **Delivery truck**

## Message history

Everything the mod says is kept, and also sorted into categories: **all messages, customers,
sales, dialog, events, shop, tutorial and notices**. Comma and Period step through the current
category and Shift jumps to the first or last message. The bracket keys change the category.
Only messages from playing are kept: the menus, the pause menu, the save screen and the mod's own
screens are left out, and the history starts again when you go back to the main menu. During a
conversation, Backslash and Shift+Backslash repeat its lines directly (see [Dialog](#dialog)).

## Sound cues

You can listen to each cue in the key list (Shift+F1, then the sound cues section, then Enter).

| Cue | Meaning |
| --- | --- |
| Move in a list | Moving in a list |
| List wraps around, or category change | The list wrapped around, or a category changed |
| End of a list, or a wall | End of a list (when wrapping around is off) or of a value, or a wall |
| Activate | An item was activated |
| Error | Something did not work |
| Building placed | A building was placed |
| Cannot place here | A building cannot go here |
| Floor cursor step | One step of the shop floor cursor. The pitch is lower in the back room. |
| Building under the cursor | The cursor is on a building |
| Customer comes in | A customer walked in |
| Customer upset | A customer did not find what they wanted |
| Map step | One step on the map in walk mode |
| Arrived, or shop closed | Arrived somewhere, or the shop closed |
| Place reached on the map | Reached a place on the map |
| Panel opens, Panel closes | A panel opened or closed |

Activate, Building placed, Panel opens and Panel closes play only when the game makes no sound of its own for the action. Most
game buttons click, shelves, storage, machines and the truck open with the game's own sound, and
placing a building has one too, so you hear that sound instead of the mod's. When the game would
play the same sound twice at once (closing a shelf or the truck closes both halves of the screen),
the mod lets it play once.

## Steam achievements

Steam shows an unlocked achievement only in its overlay, which screen readers cannot read. When the
game unlocks one, the mod says "Achievement unlocked:" with its name and description as Steam gives
them. To turn this off, use **Steam achievements** in the mod settings.

## Mod settings

F5 opens the settings. Changes are saved at once. Left and Right change a value, and Enter turns a
setting on or off. Each section starts with a heading of its own: Page Up and Page Down jump to the
headings, so you hear the section name alone, and Down goes to its first setting.

- **Speech and language:** game language (every language the game has, plus your translation
  files), language of the mod, speech output (Auto, NVDA, JAWS, OneCore, SAPI and others), the
  voice, speed and volume of Windows speech (only listed while no screen reader speaks; Automatic
  takes a voice that speaks the mod's language), say
  position in lists, write speech to the log file, detailed log for bug reports
- **Announcements:** customers coming in and getting upset (when the game shows their angry face, as
  they leave without most of what they wanted; their line in the message box says why), customers
  leaving the shop (customers
  who come in or leave together are said in one message: within 1 second, or as long as you choose),
  sales at the cashier, customers taking
  goods from shelves (off by default: the red "-2 Candy" the game shows over the customer, with
  their name; the sale at the cashier is said either way), goods customers asked for and did not
  find (on the map and in shops, see Town map), empty shelves,
  deliveries and machines (also covers storage full), customer speech bubbles (trust level-ups are
  always announced), every change of money (a sale, a purchase, a
  lottery ticket or a building you sell is said once, with the money you have now), read dialog
  automatically, faces and story pictures in conversations, shaking pictures in conversations,
  tutorial notes and tutorial key hints, Steam achievements, weather (rain and fog), the time of day
  while the shop is open (Daylight, Evening), autosave notices (manual saves and save failures are
  always announced), employee activity, and **Key hints
  (how to use a screen)**: the mod's own instructions, such as "press N to go to the map" after a
  message, "Tab returns to the shop floor" on the toolbar, the settings' introduction and the
  instructions in Ctrl+I details. Turn it off once you know the keys: the messages stay, only the
  instructions go. F1 and the key list always list every key. The tutorial's key hints need both
  this and the tutorial setting.
- **Sound cues:** sound cues on or off, menu sounds, the overall sound cue volume
- **Volume of each sound cue:** a section of its own, so Page Down skips it
- **Controls:** wrap around at the ends of lists, skip the logo intro and shorten the loading fade,
  the wait before Enter can choose a reply in a conversation (0.5 seconds, so that one press too many
  chooses nothing), camera follows the shop cursor, controller support, controller vibration, how
  long a controller button is held for its second action (0.6 seconds), and how fast a held direction
  repeats (off, slow, normal, fast)
- **Reset all settings to defaults:** press Enter twice. A game language chosen in the mod goes back
  to the game's own choice as well.

The settings are stored in `BepInEx\config\com.wightfall.hometownstoreaccess.cfg` in the game
folder, which you can also edit with a text editor while the game is closed.

## Languages and translation

The mod speaks the game's language. The game itself offers English and Thai in its options. The mod
makes all the game's languages available: English, Thai, Japanese, Indonesian and Traditional
Chinese. Choose them in the game language setting (F5, or the Options screen). The mod's own messages
are translated into the same five languages. With the mouse, the game's own language list (English and
Thai only) works too: what you pick there replaces a language chosen in the mod. A language chosen in
the mod also becomes the game's own choice when it is English or Thai.

The game's Japanese, Indonesian and Chinese text is mostly untranslated in the demo. The mod ships
complete translations of the game text for these languages (story, items, places, customers and
menus, including the new lines of game version 0.8.2), in
`BepInEx\plugins\HometownStoreAccess\translations`. Text the game still lacks falls back to English
instead of showing an error. When a later game version rewrites a line or translates it itself, the
mod leaves its own translation of that line out and speaks the game's, so you never hear an old text
in place of a new one. Some captions the game leaves in English in every language ("Next Day", "Quit
To OS", the reward screen and others) are spoken in your language too. A few spelling mistakes in
the game's Thai text that make a voice misread them are corrected (for example
"ปฏิเสธ" for Decline); the game shows the corrected text too.

Language names are also said in English ("ไทย, Thai", "日本語, Japanese"), so you always hear which
language you picked. With the mod language on Automatic, the mod speaks the game's language. If your
voice cannot read Japanese or Chinese letters, set the mod language to your own in F5: the game can
then show another language while the mod keeps speaking yours.

For any other language, you can translate both the mod and the game text with plain text files in
`BepInEx\plugins\HometownStoreAccess\lang`. Changes load while you play, without restarting. See
[docs/TRANSLATING.md](docs/TRANSLATING.md).

## Troubleshooting

- **No speech at all:** check that `winhttp.dll` and the `BepInEx` folder are in the game folder.
  Then look at `BepInEx\LogOutput.log`: it should contain "Hometown Store Access". If your screen
  reader is not picked up, set the speech output to it in the settings (F5). When the output you
  choose cannot start (it is not installed or not running), the mod says so and uses the best one
  available.
- **Without a screen reader, messages in your language are silent:** Windows has no voice for that
  language. The mod says so once, in English. Add a voice in Windows Settings, Time and language,
  Speech, then start the game again, or choose another speech output in the settings (F5).
- **Speech is too chatty:** turn off announcements you do not need in the settings, for example
  every change of money.
- **"Part of Hometown Store Access is not working":** a game update has changed something the mod
  needs. Only that part fails; everything else goes on working. The message names the version of the
  game and the version the mod was made for. Look for an update of the mod (start the installer and
  press **Check for updates**). When there is none yet, please report it as described in the next
  point.
- **Something is not read or does not work:** press Ctrl+Shift+R to read the whole screen and
  F1 for the keys. Please report it in an
  [issue](https://github.com/wightfall/HometownStoreAccess/issues) with `BepInEx\LogOutput.log`
  attached. The log also contains everything that was spoken, which shows exactly where it went
  wrong. **Detailed log for bug reports** in the settings adds more detail to it.
- **The game opens with the wrong language:** set the game language in F5. Any
  `<code>.game.txt` file in the lang folder adds that language.
- **Developer cheats:** the game turns on hidden developer cheats when F1 is pressed three times
  within a second. Since F1 is the mod's help key, the mod stops those presses from counting and
  switches the cheats off when the game starts. Set `AllowDevCheats = true` in the `[Debug]`
  section of the settings file to keep them.
- **Escape in a text box:** Escape in a text box (shop search, save names) only stops editing;
  press it again to close the screen.
- **Everything went quiet or empty:** F3 is the game's own key for hiding its on-screen interface
  (for screenshots). The mod says when it is hidden; press F3 again to show it.
- **Saves:** saving from the pause menu (Save, then New save or an existing save) says "Saved as"
  with the name (or reports an error if the name is invalid or the file could not be written).
  Autosaves announce when complete unless **Autosave notices** is turned off in F5. Shift+Enter
  renames a save and Delete (or Ctrl+Enter) removes it, in the save and load lists.
- **The game feels slow:** the mod itself needs well under a millisecond per frame, and it checks
  the lang folder and looks for a controller on a background thread, so neither ever holds up a
  frame. If you turned off Skip the logo intro, the main menu appears only after the intro (about
  15 seconds); any key skips it.

## Building from source

You need the .NET SDK (8 or later) and the game. The plugin compiles against the game's assemblies,
which are not part of this repository. Set `HOMETOWN_STORE_DIR` if the game is not in the default
Steam folder.

```
dotnet test tests\HometownStoreAccess.Tests\HometownStoreAccess.Tests.csproj
dotnet build src\HometownStoreAccess\HometownStoreAccess.csproj -c Release -p:DeployToGame=true
powershell -ExecutionPolicy Bypass -File tools\build-release.ps1
```

`DeployToGame` copies the plugin into the game. `build-release.ps1` runs the tests and writes the
release zip and the installer to `dist\`. It needs `docs\release-notes\<version>.md`, the release
notes the installer shows in its What's new box.

### Test commands

The mod has commands for testing it in the running game. They change the game like cheats do, so
use them only on a test save:

- **Back up your saves first.** The game always autosaves to AutoSave, the save that Continue
  loads, even when you loaded another slot. Copy the folder
  `%USERPROFILE%\AppData\LocalLow\Circle Cat\Hometown Store\saves` before testing and put it
  back afterwards (Continue loads the save with the newest file time, so keep the times).
- Load your test save with **Load game**, never with Continue.

To turn them on, close the game and set `TestHooks = true` in the `[Debug]` section of
`BepInEx\config\com.wightfall.hometownstoreaccess.cfg` (`Verbose = true` adds detail to the log).
Then every line written to `BepInEx\hsa_cmd.txt` in the game folder runs as a command: the mod
reads the file 20 times a second, runs each line and deletes the file. For example, in a command
prompt in the game folder:

```
echo state> BepInEx\hsa_cmd.txt
```

The results, and everything the mod says (lines with `[Speech]`), are written to
`BepInEx\LogOutput.log`. The game runs on behind other windows, so commands
work there too, but `pad` is ignored until the game's window is in front. Write the next command only after the file is gone (writing it
again before then replaces the commands not yet read). Several lines in one file run together: key
presses with the same Shift, Ctrl and Alt arrive in the same frame, and another combination or the
same key again in the next frame. Lines that start with `#` are skipped.

Names are the game's English asset names, and part of a name is enough, in any case (`Incense`
finds "Incense Sticks"). `buildings`, `trades`, `places` and `journals` list them. When you are
done, set `TestHooks = false` again and delete `BepInEx\hsa_dumps` and any `BepInEx\hsa_*` files.

**The mod itself**

| Command | What it does |
| --- | --- |
| `help` | Writes the list of commands to the log. |
| `state` | The active mod screen, how many items its list has, and what is focused; also written to `BepInEx\hsa_state.txt` at once, with the sound cues played and the speech sent since the last `state`. |
| `items` | Every item of the active screen's list as it is spoken, with its section, and which one is focused. |
| `setting <name> <value>` | Changes a mod setting by its name in the settings file, for example `setting WrapAround false`. It is saved, as a change in F5 is. |
| `say <text>` | Speaks the text. |
| `key <KeyCode> [shift] [ctrl] [alt]` | Presses a mod key, with Unity key names such as `DownArrow`, `Return`, `PageDown`, `F1` or `B`. Only the mod sees it: keys the game reads itself (Escape, the speed keys 1 to 3, typing into a text field) need a real key press. |
| `pad <buttons> [frames]` | Controller input, held for that many frames (2 if not given; holding about 0.6 s, as for the key list, needs about 240). Buttons: `a b x y start back lb rb ls rs up down left right lt rt`, sticks: `lsup lsdown lsleft lsright rsup rsdown rsleft rsright`. |
| `pad connect`, `pad disconnect` | Does what plugging a controller in or out does: says so, and makes the instructions name the controller's buttons, or the keyboard keys again. |
| `achievements` | The game's Steam achievements: whether Steam is connected, whether each one is unlocked, what the mod says when it unlocks, and whether the guard below is on. |
| `achievement <name or number>` | Says that achievement's announcement, to hear how it is read. It unlocks nothing. |
| `achievement lock <name or number>` | Locks that achievement again on Steam, to undo a test that let the game unlock it. |
| `cues`, `cues play` | Every sound cue: its length, its loudest point and its volume setting. `cues play` also says each one's name and plays it. |
| `click <path>` | Presses the button at that path in the scene (the paths are in a dump). |
| `pictures [conversation]` | Lists the conversations' story pictures, every portrait that changes from one line to the next, how often the pictures fade, dim or shake, and the portraits' entries in the game's collection. With a conversation name (or part of it): each of its lines with its speaker and its pictures. |
| `pick <dropdown> <item>` | Opens the shown dropdown with that object name (as in a dump, for example `Language`) and clicks its item (counted from 0), as the mouse does. |
| `dump [name]` | Writes the screen's interface tree to `BepInEx\hsa_dumps\ui_<name>_<time>.txt`. |
| `world` | Writes the shop grid, the buildings and the customers to `BepInEx\hsa_dumps\world_<time>.txt`. |
| `hooks` | After a game update: the game's version and the one the mod was made for, how many of the game's methods the mod is hooked into, which of them could not be found, and the screen objects the mod looked for in this scene without finding them. |
| `bindings` | The game's own keys, as its input settings have them, to compare with the mod's. |
| `tutorial` | The tutorial: which steps are done, what each one says (in a conversation or in the note box), and what the mod's hint is now. |
| `perf [seconds]` | Measures for 5 seconds (or as many as given) how long each part of the mod takes per frame, and logs `[perf]` lines. |

**Money, goods and buildings**

| Command | What it does |
| --- | --- |
| `cash <n>` | Adds money; a minus sign takes it away. |
| `item <name> [n]` | Puts goods into the storage. |
| `truck <name> [n]` | Puts goods onto the delivery truck (in the morning, opening the shop then asks first, as the game does). |
| `employee [name]` | Every employee of the game, hired or not; with a name, hires that one. |
| `spawn <customer> [n]` | That many customers of that kind come into the shop now (open the shop first). |
| `leave <n>`, `leave cust:<id>` | The n-th customer in the shop (in the order they came in), or the customer with that id (as the scanner's detailed log names them), walks out. |
| `stock <item> [n]` | Puts goods straight onto the first placed shelf that can hold them. When no placed shelf can, the log names the shelves that can. Events that ask for goods on shelves count these. |
| `blueprint <name> [n]` | Adds buildings to your blueprints, to place in build mode. |
| `buildings` | Lists every building with its kind and category. |
| `upgrade`, `upgrade now` | Queues a shop upgrade, as an event's reply does (the game does it when the day's summary opens), or does it at once. Use a test save: the shop really grows. |
| `weather [Clear, Rain or Fog] [0-100]` | Writes the weather to the log (kind, strength and whether the daily roll is on), or sets it as the game's developer panel does (the strength is 50 when not given); the mod then announces the change. |

**Shops and the map**

| Command | What it does |
| --- | --- |
| `trades` | Every shop, how many goods and buildings it sells today, and whether it is unlocked. |
| `trade <shop>` | Opens that shop's screen without travelling. |
| `places` | Every area of the map with its places and road signs: name, unlocked or not, today's stock, lottery or vehicle shop, where you are, the events waiting there, and the places the map hides. Open the map once first. |
| `unlock <place>`, `unlock all` | Makes that place, or every place, available on the map, as a reward does. |
| `points <n>` | Sets today's travel points. |
| `goto <place>` | Does what arriving at the place does: uses a travel point if you move, checks the events, and opens the shop, lottery or vehicle screen. Your token on the map does not move. |
| `open lottery`, `open vehicle`, `open characters` | Opens the lottery, the vehicle shop or the character collection. |
| `lottery`, `lottery win`, `lottery lose` | Writes today's lottery tickets and draw to the log; with `win` or `lose`, the next ticket you pick wins or loses. |

**Events, story and rewards**

| Command | What it does |
| --- | --- |
| `journals` | Every event of the event journal: its name (or the name the mod gives one without a name), whether it is not started, in progress or finished, hidden or repeating, and its tasks. |
| `journal <name>` | Starts that event: it is added to the event journal. |
| `journal check` | Checks the tasks of every event now, as the game does when you arrive at a place. |
| `events` | Lists every story event the game's own developer tool can run. |
| `event <name>` | Runs that story event now. |
| `dialog`, `dialog <name>` | Lists the conversations that have replies; shows that conversation. |
| `reward money <n>`, `reward item <name>`, `reward blueprint <name>`, `reward customer <name>`, `reward employee <name>`, `reward trust <customer>`, `reward budget <customer>`, `reward wish <customer>`, `reward trade <place>`, `reward vehicle <Motorcycle or Car>`, `reward looks <customer> [n]` | Shows that kind of reward screen, to hear how it is read (`reward looks` shows n new looks, made of the customer's own pictures). It only shows the screen and gives nothing. |
| `looks` | Lists every reward in the game data that gives a customer new looks (at the end of a conversation, a reply or a story event), then each customer's looks. In the demo six rewards do. |

**Game text**

| Command | What it does |
| --- | --- |
| `table <table> [entry]` | How each language resolves a game text table, and one entry of it. |
| `export <locale>` | Writes the game's own texts in that language (`th`, `ja`, `zh-HK`, `id`, `en`) to `BepInEx\hsa_export_<locale>.txt`. |
| `missing <locale>` | Writes the game texts that language lacks to `BepInEx\hsa_missing_<locale>.txt`, as a template for a translation file (see `docs/TRANSLATING.md`). |
| `outdated` | After a game update: writes the translated lines whose English text the game has changed to `BepInEx\hsa_outdated.txt`, each with the new English text and the translation the mod now leaves out. |
| `marks` | Writes `BepInEx\hsa_english.marks.txt`, the marks of the English lines the translations were made for, once they fit the game again (see `docs/TRANSLATING.md`). |

**How to test with them**

- **A full shelf:** `stock Candy 5`, `stock Bread 5` and so on put each kind of goods on the first
  placed shelf that holds it (for another shelf: `blueprint Wooden Shelf` and place it in build
  mode first). Walking onto the shelf reads every stack.
- **Every place on the map:** in the evening, `unlock all`, `points 40` and `places`. Then go to
  each place with Up, Down and Enter (or `goto <place>`), and close each shop with Escape. After
  each trip the focus is on the place you arrived at.
- **An event:** `journals` shows them all. `journal Shaman` starts the temple event and you hear
  "New event: Event at Temple"; J reads its tasks. For its goods: `blueprint Altar`, place the
  altar shelf, `stock Incense`, `stock holy water` and `stock Sacred Thread`. Then travel to the
  temple (or `goto Temple`): every task is done and the event ends.
- **Rewards and conversations:** `reward trade VillageHead`, `reward item Candy`; `dialog` lists
  the conversations with replies, `dialog <name>` plays one.
- **A winning lottery ticket:** `lottery win` and `open lottery`. Buy a ticket, then pick any of the nine.
- **The controller:** `pad a`, `pad back 240` (holds Back: the key list), `pad rt 240` (holds the
  right trigger: the current goal). After a `pad` command the instructions name the controller's
  buttons (F1 or `pad back` tells), and a real key press brings back the keyboard keys.
  `pad connect` and `pad disconnect` say what plugging a controller in and out says.
- **Achievements:** `achievements` lists them; `achievement Money1000` says how "Money 1,000" is
  announced. No test command unlocks an achievement. A test can still make the game unlock one
  itself (a conversation, money, a reward), so while the test commands are on, the game's own
  unlocks are not sent to Steam: they are written to the log instead.
- **Weather:** `weather Rain 85` says "Weather: heavy rain", `weather Fog 35` "thin fog" and
  `weather Clear` "clear sky"; T then says it too.
- **Sound cues:** `cues play` plays every cue after its name. Each should be clearly audible, also on
  laptop speakers.
- **A translation:** `missing ja` writes what the Japanese game text lacks.
- **A new game version:** `hooks` first, then `outdated` and `missing ja`. Then play the tutorial from
  New game: it goes through nearly every screen.

The code is organized like this:

- `src/HometownStoreAccess.Core`: engine-independent logic with unit tests: translations,
  navigation, text cleanup, the shop floor and map models, controller mapping, message history and
  translation files.
- `src/HometownStoreAccess`: the BepInEx plugin, with speech, screens, game hooks and audio.
- `src/HometownStoreAccess.Installer.Core` and `src/HometownStoreAccess.Installer`: the installer.
- `tests/HometownStoreAccess.Tests`: the unit tests.

## License

The mod is MIT licensed, see [LICENSE](LICENSE). It bundles Prism (MPL-2.0) and BepInEx (LGPL-2.1).
See [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md). Hometown Store is made by Circle Cat. This
is an unofficial fan mod and is not affiliated with the game's developers.
