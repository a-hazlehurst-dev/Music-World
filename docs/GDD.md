# Music World: Game Design Document (first draft)

**Status:** first draft, December 2026. Items marked **[Prototype]** are in the first playable
prototype. Items marked **[Later]** are planned but not built yet.

## Pitch

You are a street musician with an acoustic guitar. You can't move: your music does the
fighting. People walk past, and your playing wears down their resistance until they stop,
listen and drop a tip. Win them over with a moment of brilliance and they become fans.
Between sets you manage a career: buying upgrades, applying for busking permits and
competing with rival buskers for the best pitches.

**Genre:** a hybrid of an incremental auto-battler (in the style of Vampire Survivors or
planet-defence games) and a simplified management game (in the style of Football Manager).

**View:** top-down 2D (Unity 6, Universal 2D URP).

**Art style:** clean flat vector shapes in a bright pastel palette for daytime, and a muted purple
dusk palette for evenings with lit windows and glowing street lamps. 1 tile = 1 unit (128 px, PPU 128).
**[Prototype: drawn from code-generated shapes; midday and evening permits alternate]**

## Core loop

1. Buy a permit for a location, day and time slot at the Town Hall, or busk without one and risk a £10 police fine. **[Prototype]**
2. Set up: pick where the busker plays at the venue, and put out anything else you own (see Setting up). **[Prototype]**
3. Play the set. Passers-by walk past; your music "attacks" them. **[Prototype]**
4. Win them over for tips and fans. **[Prototype]**
5. Spend tips on upgrades; fan count opens new venues and better equipment. **[Prototype: upgrades. Later: venues and equipment]**
6. When the set ends, go straight back to the town map (with a short summary of the set) and plan the next one. **[Prototype]**

## Setting up (the prep stage)

Between a venue's briefing and the set, the player sets up. **[Prototype]**

- **Placing:** click the ground to put the busker (with their instrument and guitar case) there. The mouse shows a green or red
  spot, the reason if it won't go there, and a ring for how far the music reaches. WASD, the arrow keys or a right-drag move the view.
- **Items:** at the start the only item is the busker. Once they own the folding chair it's an item too: it goes within reach of
  the busker, moves with them, and can be left packed. Later equipment joins the same tray.
- **Time:** 5 game minutes for each item placed (`BuskingSession.PrepMinutesPerItem`), which pass when the set is started. Going back
  costs nothing. The set is still an hour, unless a permit runs out first: a one-hour permit started on time gives 55 minutes with
  just the busker. Arrive early and the setting up is done before the permit starts, so the set is a full hour. If too little
  of the permit would be left (under 15 minutes), the screen says so and offers to play without it. The pub has to still be open when you're ready.
- **Where:** not on the paths people walk along or just below them (the crowd needs room), on props, in a ticket queue, or by and
  behind a station's gates. Indoors it's anywhere on the stage.
- **Next time:** each venue remembers the last set-up (saved with the game), so starting again is one click. "Usual pitch" goes back to the middle.
- **Balance** (simulated at the Market Square; 25 to 30 sets a spot for a guitarist, 160 for a drummer): a guitarist wins over about 8 people wherever they set up.
  A drummer wins about 11 at the usual pitch and about 16 at the best spot tried, below the lower path (tips up by about half).
- A guitarist can still walk about during the set. A drummer can't, so the spot matters more for them.

## The busker (hero)

- The player names the busker and picks their gender (female or male) at the start.
  Every busker starts at 18. **[Prototype]**
- Static: stands on a pitch and cannot move. **[Prototype]**
- **Energy (fatigue):** the busker has 100 energy. It goes up and down quickly (the slow, sleep-driven
  tiredness is **sleepiness**, below). A set uses 20 (down from 45, so energy doesn't drop so quickly), drained over the set. You can still start a set with less
  (anything from 5 up): you're **worn out** while below 20, and your powers (damage, strum speed, crits, Power
  Chord charge) drop by up to 40% at 0 energy, getting weaker as the set drains you. A "Worn out: powers -N%"
  badge shows during the set, and the permit screen warns before you start. A fresh busker manages four full-power gigs.
  Below 40 energy they're tired and strum more slowly (down to 70% speed when empty).
  You can see it: below 40 energy the busker hunches (up to 10% shorter, a little wider, leaning over) and
  greys and fades (up to 65% grey, 25% see-through), and their notes shrink (down to 60% size when empty).
  It eases in and out as energy changes. **[Prototype]**
  You can **rest for an hour anywhere** (the map's Rest button, the permit screen by a venue, a workplace):
  +20 away from home, +35 at home. Resting also passes time, so it replaces the old Wait 1 hour button.
  On the Home screen, resting for an hour gives back 35; sleep gives back 35 an hour (under 3 hours from empty).
  Energy shows in the top bar and on the permit screen. **[Prototype]**
- **Hunger (food):** the busker has 100 food. It drops 4 per in-game hour awake, 6 extra per set,
  and 15 overnight. Below 30 they're hungry and strum more slowly (down to 75% when empty, on top
  of tiredness); at 0 they're starving and can't start a set. Food at home is always free: a Sandwich
  (+25, 30 minutes) or a Hot meal (+60, 1 hour). The food counts first and then the time, sitting down, so eating always leaves you better off. Out and about it costs: a Snack from a venue's kiosk (£2, +15),
  or the Market Square's cheaper stalls.
  Food shows in the top bar (red when hungry), on the Home screen and on the permit screen. **[Prototype]**
- Instrument: a standard acoustic guitar, plus vocals. **[Prototype, placeholder shapes]**
- Plays automatically at passers-by within range. **[Prototype]**
- The player can click a passer-by to focus attacks on them while they're in range (a coral ring and
  arrow mark them; faded when out of range). Clicking empty ground goes back to automatic targeting. **[Prototype]**
- The busker can walk slowly about the scene during a set with WASD or the arrow keys (about 1.1 units a second,
  slower up and down the street), along most of the street; the range ring goes with them. While walking
  (and for a moment after) their powers are 20% weaker: damage, strumming speed, crit chance and Power Chord
  charging. The range ring fades and a "Walking: powers -20%" badge shows. Each set starts at the spot picked while setting up. **[Prototype]**
  The open guitar case (where the tips land) stays put on the pitch while the busker walks about. **[Prototype]**
- **Bigger scenes, following camera**: every venue is now 60 units wide (about three screens; it was 28). The
  props around the pitch (trees, benches, lamps, stalls, pillars...) repeat 21 units to each side, the shop/pub
  rows and wall posters run the whole length, and ground scatter keeps the same density. The busker can walk
  most of the street (x within ±26), and the camera follows them smoothly, stopping at the scene's ends.
  Passers-by now walk in from just off-screen wherever the camera is (not from the far end of the street) and
  are removed once well off-screen ahead, so the crowd around the busker is as busy as before. **[Prototype]**
- **Taller scenes too**: the ground now runs down to y -15 (was -7), about twice as deep. The busker can walk down
  to y -11.5 and the camera follows up and down (it never goes above where it used to sit). A **second walkway** (a faint path, y -8.6 to -5.6) crosses the lower half:
  passers-by pick the street or the lower path by how much of each is on screen, so wherever the busker goes
  there are people to play to. **Camera**: each set (and each venue visit) starts with the busker in the middle of the screen. A dead
  zone (2.2 units each side, 1.3 up and down) lets them walk about without the camera moving; step out of it and
  the camera follows smoothly to keep them just inside, stopping at the scene's edges (it never goes above the
  old view, so walking up to the street shows the buildings). **Zoom**: at a venue (in a set or the briefing),
  the mouse wheel zooms in (up) and out (down), 12% a notch, eased, between half-heights of 3.2 and 9.5 units
  (5.4 is the normal view); the zoom is kept between sets, and zoomed out the camera sits lower so it never
  shows past the top of the buildings. **Look around**: hold the right mouse button and drag to move the view
  (it stays within the scene); let go and it eases back to the busker. **[Prototype]** Another staggered row of props sits below the lower path, and people only stop at
  scenery or go through doors near their own walkway. At the Riverside the river moved down to the bottom edge. **[Prototype]**
- When the busker walks off, the listening crowd shuffles after them a little: each group keeps its place
  around the busker but never stands further than about 3.6 units across (2 up or down) from them, well
  inside the range, so they stay in earshot. **[Prototype]**
- Tips go in the guitar case: a listener who tips walks over to the side of the case, pauses, and drops
  the coins in ("+£3.20" pops up over the case, a coin lands in it, and a bright "clink-clink" plays on the
  effects mix, a little different each time). The tip counts when it lands; anyone still on the way when
  the set ends has it counted anyway. Leaving bonus tips are dropped in the case on the way out. **[Prototype]**
- The player chooses the music style (genre) at any time, from the styles the busker knows. **[Prototype: keys 1-4 or buttons]**
- The busker starts out knowing only one style and learns others over time. **[Prototype]**
  - At the start of the game the player picks the style the busker knows (Folk, Pop, Rock or Blues),
    hearing each one before choosing.
  - Music lessons teach the other styles, only at the music store (Lessons section, "Learn $X"). Each new style costs more
    than the last: 2nd style £100, 3rd £200 and 3 fans, 4th £350 and 6 fans. Learning takes an hour.
  - **Style skill levels (Lv 1-20):** each known style has experience. Playing a style earns
    xp from what happens, not from time: 1 xp each time a note, bomb or power hits a passer-by, 2 xp
    for winning someone over (the reporter too), 3 more if they become a fan, and 10 xp for playing the
    set right to the end (not if the police stop it). In a test sim a new busker's set earned about 300 xp.
    Every level needs more xp than the one before: 2 x (80 + 40k + 10k²) for level k+1 to k+2, so 160, 260,
    400, 580, 800, 1060, 1360, 1700, 2080 (about 8,400 xp from Lv 1 to Lv 10), then 2500 for Lv 10 to 11, up
    to 8080 for Lv 19 to 20 (about 59,000 xp from Lv 1 to Lv 20). (Doubled from 80 + 40k + 10k², which
    levelled too fast.) Lessons and practice scale with the requirement, so they double too. (**Trial:** hero attributes replace the damage and speed below unless Options > Style bonuses too is on; see Hero level and attributes.) Each level above 1 makes that style hit
    5% harder and play 5% faster (x1.95 each at Lv 20, about x3.8 in all); for drummers it's +3% damage and +5% speed (their bombs hit groups, so they'd race ahead at high levels). The speed half means every level
    counts even when it doesn't save a hit on someone. Powers all unlock by Lv 10; Lv 11-20 add damage and skill points.
    **[Prototype]**
  - **Practice sessions** (they replaced paid lessons in a known style): practise a known style from its
    page (click its card in **Skills**), with the **Practise Folk** (or whichever style) button next to Back, so it isn't mistaken for an attribute's Practise button. Practising is
    free, takes an hour at home and uses 10 energy, and gives half what a lesson gave: 30% of the current
    level's requirement (at least 50 xp). "Too tired, rest first" shows below 40 energy. Paid lessons are only for
    learning a new style. **[Prototype]**
  - **Each style has its own skill tree of powers.** Every power (Louder Amp, Faster Strumming, Stage
    Presence, Power Chord, Chain Chord) can be had in every style, but is unlocked separately for each style with
    that style's **skill points**: each level a style gains gives it 1 point, and each
    power level costs 1 point and needs the style at a certain level. **Powers are added and levelled up in two ways**, each costing a skill point:
    a **lesson at the music store**, the quick way: an hour with a teacher, costing cash: cheap to start, each level
    dearer than the last by £10 more each time (£10, £20, £40, £70, £110, £160, £220, £290); or **practising at home**,
    the free way: no money, but it takes 3 hours for a power's first level and an hour more for each level after
    (4 h, 5 h, ... up to 10 h for the eighth). The button shows the hours before you commit ("Practise (free) · 1 pt ·
    3 hours"), the hours pass on the clock like resting does (you get hungrier and sleepier as time goes by), and it
    costs no energy. With no points the buttons say "No points". New styles are still only taught at the store. Louder Amp and Faster Strumming unlock at Lv 2 (+1 per
    power level), Stage Presence at Lv 3 (+1 per level), Power Chord at Lv 3 (then 5, 6, 8, 9), Chain Chord at Lv 4 (then 6, 7, 9, 10).
    E.g. Rock Lv 3 (2 points) lets you unlock Power Chord for Rock; it then fires only while playing
    Rock. Once Pop reaches Lv 3 you can unlock Power Chord for Pop too. With 19 points per style by
    Lv 20 and 41 power levels in a tree, the player has to choose. Money is kept for other things
    later (equipment). **[Prototype]**
  - **Level-up icon:** while any style has skill points to spend, a gold badge with an up arrow (in the colour
    of the first style with points) and "+N" (all points to spend) bobs on the left of the screen, under the
    morning paper if that's showing, labelled "Level up!". Clicking it opens that style's powers at the music store (from
    the map it walks you there first if it's open; if it's closed it opens the style's page at home instead). **[Prototype]**
  - **Skills** (home): a grid of four cards, one per style, with no buttons on them. Each card shows the
    style's name, its level (or "Not learned"), any unspent skill points, and an xp bar for how close it is to the
    next level. Click a card to open that style's page.
  - At home, clicking a style's card opens its page (Practise button next to Back; an unlearned style says "Learn at the music store") with its skill tree: level, xp bar, damage bonus, practice
    xp, skill points to spend, and the powers as a **grid of tiles** (two across) in a box that scrolls up and
    down (mouse wheel or scroll bar) so nothing runs off screen. Each tile shows the power's name, a pip per level
    (filled once owned), what it does, and an Unlock button (which says "Needs Lv N" until the style is high enough). The full list of
    unlock levels isn't shown, to keep the tiles simple. Tiles of powers
    you own are tinted in the style's colour.
    The in-set hint says whether Power Chord (and Chain Chord) is on for the style being played. **[Prototype]**
  - There's always a way forward: the map's Go home is always available, and at home Sleep is there whenever the hero isn't fully rested. When nothing on the map is usable right now, the map says so and suggests waiting or resting. **[Prototype]**
  - Levels show on the genre buttons (each known style's button also has an xp bar along its bottom,
    filling live as you earn xp in a set), on the Home screen (xp progress) and in the last-set summary
    (xp earned per style); a level-up pops up over the busker. **[Prototype]**
  - Styles not yet learned show as locked on the genre buttons.
  - More styles (Jazz, Country, Classical, Reggae...). **[Later]**

## Music

- All music is original and generated in code: a plucked-string (Karplus-Strong) acoustic guitar
  synth plays it live, so there are no audio files and nothing copyrighted. **[Prototype]**
- Each genre has its own tempo, chord progression and rhythm: Folk fingerpicking, Pop strumming,
  Rock palm-muted power chords, Blues twelve-bar shuffle. **[Prototype]**
- Every note attack plays a melody note from the genre's scale; crits add a bright double-stop and
  Power Chord plays a big strum. **[Prototype]**
- **Instrument: Guitar, Bass, Keyboard or Drums**, picked on the start screen ("What do you play?" has a button for each on
  the right). It changes the busker's look (a small street kit in front of them: red bass drum, snare, brass
  hi-hat, sticks in hand; on the map a drum at the waist with two sticks), the backing music, the attack sounds
  and the style cards' blurbs. The profile says which they play. **[Prototype]**
  - **Play any instrument you own:** the one picked at the start goes in the hero's equipment, and it isn't for life. The
    others are for sale second-hand, first on their own tab at the music store (guitar £80, bass £110, keyboard £130, drum
    kit £150), and then the hero can switch between any they own: from the instrument in the profile's equipment, from its card at
    the store, or while setting up for a set (a "Playing" row above the tray, once they own two). Never in the middle of
    a set. Hero level, attributes, styles and songs carry over; a skill like the Drum Roll only shows with its own
    instrument, and how good they are at it is kept. Old saves get the instrument they were playing. **[Prototype]**
  - **The bass guitar:** each note is a **cone of sound** that spreads out from the hero towards their target and hits
    **everyone inside it**, 18 degrees either side of its middle line. The nearer someone is to that line, the harder
    the hit: full on the line, down to 30% at the edge. It also **gets weaker the further it goes**, down to 40% at the
    end of the range. The sound runs out to the edge of the hero's range at 9 units a
    second, so people further off are hit a moment later, and it's aimed at where a walking target will be. The police
    are only hit if they're the target. Its notes are **slow**: 40% longer between them. They start 35% stronger than a
    guitar note, and are weaker than one beyond about 40% of the range, so it's best up close and against a crowd.
    The range is 15% larger (6.0) and you can walk about. The cone is drawn in the style's colour, brightest along the
    middle, with waves running up it that fade as they go. (Chain Chords and Power Chords work as on the guitar.)
    A landed note gives 40% more experience (once a note for the hero, however many it hits), so it levels at the same
    pace. It has a bass line for each style (Folk roots and fifths, Pop bouncing octaves, Rock driving eighths, Blues a walking line), an octave below the guitar
    and in a rounder tone; its attack notes are a melody high up the neck. The hero holds a blue electric bass, on the
    map too, and the music store has a Bass tab. No skill of its own yet, like the guitar. Sim (40 sets x 8):
    about 2.2 win-overs a set, the same as a guitarist. **[Prototype]**
  - **The keyboard:** **quick chain lightning notes**: each hits one person, then bounces with a crackle of lightning to
    the nearest other person within 3.5 of them, for 70% as much. With nobody near enough it stops at the first. They're
    light, 44% less damage each than a guitar note, with 30% less time between them, and drawn smaller, with a glow and
    electrical sparks crackling behind them (the Chain Chord's too). The police are never bounced to. The Chain Chord is still the bigger, stronger one. It stands on a crossed stand, so like the drummer the hero **can't walk about**, and makes up for it with a
    25% larger range (6.5). A landed note gives 30% less experience (once a note for the hero, not again for the bounce), so it levels at the same pace. An electric piano
    sound made in code, with both hands: Folk rippling broken chords, Pop a chord on every beat, Rock pounding eighths,
    Blues boogie-woogie. The hero's hands take turns on the keys; it shows on the map too, and has its own store tab. No
    skill yet. Sim (40 sets x 8): about 2.2 win-overs a set, the same as a guitarist. **[Prototype]**
  - **The drummer plays with their sticks:** each stick turns about its grip, snapping down onto its drum (left:
    snare, right: hi-hat) on a stroke and bouncing back up. They follow the backing beat stroke by stroke (snare,
    toms and fills on the left; hats, ride, shaker and crashes on the right), strike the hat on every counted hit
    (both sticks on the open hat on 4), alternate hand to hand, low and fast, through a Drum Roll and finish it with
    both, play a Flam as a soft left grace then a big right accent, and take a big swing at a Cymbal Crash.
  - **Drums are synthesised in code too** (apart from the crash, which uses a CC0 recording): kick (a sine dropping in pitch), snare (two tones plus
    bright noise), closed and open hi-hat, ride, crash, rim click, brush swish, shaker and three toms.
  - **Four original beats**, one bar of eighth notes each, at the style's tempo and swing:
    - Folk (96 bpm): soft brushes on every eighth with a shaker, gentle kick on 1 and 3, rim click on 2 and 4.
    - Pop (116 bpm): bouncy kick (1, the "and" of 2, 3), snare on 2 and 4, closed hats with an open hat into
      the next bar, a crash every 4 bars.
    - Rock (132 bpm): driving kick (1, 3 and the "and" of 3), big snare on 2 and 4, eighth-note hats, a crash
      every 4 bars and a tom fill rolling down the kit every 8th bar.
    - Blues (88 bpm, shuffle): ride cymbal shuffle, feathered kick on every beat, snare on 2 and 4 with ghost
      notes, hi-hat foot on 2 and 4.
  - **Counting the bar:** each of the drummer's attacks is counted 1, 2, 3, 4 as a four-beat bar: closed hi-hat
    on 1, 2 and 3 (1 accented, with a snare on 2), an open hi-hat on 4, then back to 1. The count pops up by the drummer (4 in
    coral). **Synced to the backing bar:** the count is the beat of the backing beat's 4-beat bar, not the
    drummer's own tally. When the sticks are ready, a hit is armed and lands on the next beat (the hat, and the
    bomb thrown at that moment); the stick speed is banked, so the average hit rate stays the same, just lined
    up with the beat. Sticks faster than three-quarters of a beat may also hit the "and" between beats (a soft
    closed hat, "&" pops up). If the audio isn't running, the drummer falls back to their own timer.
    **Missing the beat:** at low style levels the drummer sometimes slips behind the beat: 40% of hits at
    level 1, 4% less each level, never from level 11 (unless tired). Tiredness adds to it at any level: +15% when tired (energy under 40), rising to +30% as energy runs out, and +10% more when sleepy (75% at most). A slipped hit comes in 0.05-0.11 s late (a little
    softer), the count pops up grey with "late", and its bomb does 60% damage and looks grey and colourless
    (grey ball, faded band and shine, pale spark, grey burst).
  - Drum sounds: a crit adds a crash and snare; Drum Roll plays one roll per use (see below), with no extra
    sound per hit. The kit is synthesised in code and kept crisp: the snare is a stick click, a tuned body
    and short snare-wire noise band-passed around 4.5 kHz (ghost strokes shorter still), and the hats,
    ride and shaker use band-passed noise too, rather than raw white noise, which sounded like static. The crash is a recorded crash cymbal (CC0, from Versilian Studios' VSCO 2 Community Edition; see Assets/_Project/Audio/SFX/Resources/CREDITS.md), stored as a WAV in a .bytes file (so it stays out of Git LFS), loaded at start and played from memory for every crash, with a touch of room reverb. If the file is missing the game falls back to a synthesised crash, modelled on that recording: its sound was measured in twelve frequency bands (level, swell and fade of each), and the synth plays noise through twelve matching steep band-passes with those shapes, plus the recording's sixteen strongest ringing tones (1.3 to 6.2 kHz, in slightly detuned pairs for shimmer) and a short bright splash at the hit. Band by band it matches the recording to within about 10% from 0.1 s on. The band-pass filters run twice per sample so high, wide bands stay stable instead of whistling. The Cymbal Crash power plays just that crash, with no snare. **[Prototype]**
  - **Drummers can't walk**: they play from behind their kit at the pitch, so the movement keys do nothing
    (the in-set hint leaves out WASD). They can still sit on the chair (it's within reach of the pitch). **[Prototype]**
  - **Drum powers are area-based** (the guitar's are mostly single-target):
    - **Beat bombs** (the basic attack): instead of a flying note, the drummer lobs a little bomb in the
      style's colour (dark band, shine, a fuse with a fizzing spark) up and over in an arc. It aims at **where its
      target was when it was thrown**, then drifts after them only a little (0.8 units a second, slower than
      people walk), so people walking past can still partly get out of the way. Sim: a target standing still
      or strolling at 0.8/s took a full-centre 2.2, at 1.5/s 1.6 (edge of the blast), at 2.5/s it got clear. It bursts with a ring of light, hitting **everyone within 1.4 units**: 86% of a hit in the middle,
      fading to 38% at the edge (nerfed three times: 100% on the target plus 50% nearby, then 60%/25%, 40%/15%, 35%/13% within 1.1; raised to 80%/35% within 1.4 when the powers were removed, then 86%/38% when drum levels were slowed to +3% damage a level, so drummers keep pace early and don't race ahead later). Each bomb is **thrown ahead** of someone walking, to where they'll be when it lands (it used to land where they were, so walkers mostly got clear). Bombs fly
      at 5 units a second (notes fly at 11), so they're easy to watch.
    - **Bigger range:** drums carry further than a guitar, so the drummer's range is 40% larger (7.3 instead
      of 5.2; the range ring grows to match). In return, a beat bomb lands softer the further it's thrown: full
      strength up close, down to 80% at the very edge of the range (decided when it's thrown, by the distance to the target).
    - **Drum Roll:** now a skill the player sets off themselves (see Skills, under Hero level and attributes), not an automatic power.
      Its sound is a real drum roll, with a variant for each style, lasting as long as the hits: (a beginner's strokes stumble, and even out with skill)
      Folk: soft brushes swirling on the snare with a shaker (16 strokes/s).
      Pop: a snare roll in double strokes (R R L L, 24/s), each bounce softer and slightly uneven like real
      hands, swelling up. Rock: single strokes on the snare, then down the
      toms (high, mid, low) over the kick (20/s). Blues: a swung, shuffling roll (long-short)
      on the snare with the ride. Each roll just stops at its last stroke: no closing snare, kick or crash. **[Prototype]**
    - **Cymbal Crash** (the Chain Chord slot): "everyone nearby stops for 2 seconds and takes minor damage; each
      level makes the pause longer". Every 6 seconds it lands on the biggest bunch of people in range. Everyone
      within 4 units of it takes minor damage (0.35 of a hit, the same at every level), and everyone walking near
      it (or anywhere in the busker's range) stops: a white "!" pops up and they stand and look for 2 s at level
      1, half a second longer each level (4 s at level 5), before walking on. (Was a heavier blast, 0.8 + 0.2 x
      level of a hit within 2.2 units, with a fixed 2 s pause.)
    - **Flam** (drummers only, a third skill; unlocks at style level 3, max level 5): a flam at the target (or
      the nearest person): **two bombs**, one from each stick 0.06 s apart, landing just either side of them.
      Each is a normal beat bomb's size and does a normal bomb's damage (less the further it's thrown), plus or
      minus up to 1 point. They have a **shimmering silver outline** (pulsing brighter, with a white glint
      running round it). Every 5 s at level 1, half a second faster each level (3 s at level 5), and each bomb
      hits 10% harder a level (+40% at level 5). A "FLAM!"
      popup and a two-stroke flam sound, voiced per style. Guitarists don't see it in their skill tree.
      (Replaced a soft grace bomb plus a big accent of 1 + 0.25 x level.) **[Prototype]**
    - Bigger Drums (Louder Amp), Faster Sticks (Faster Strumming) and Stage Presence work the same.
      The skill tree, profile and in-set hint use the drum names.
    - Sim: a beat bomb on someone standing still hit them for 3.4 (was 5.6) and someone 0.7 away for 2.2;
      when the target walked away it only caught them at the edge (1.5). Cymbal Crash hit both of the close
      pair for 5.6 each. **[Prototype]**
- **Power cooldowns** (during a set, bottom left): a card for each power the busker has for the current style
  (Power Chord, Chain Chord / Cymbal Crash, and Flam for drummers), with a bar that fills as it
  recharges and the seconds left (allowing for walking, tiredness and so on slowing it). When charged the card
  lights up in the style's colour and says READY (it goes off at the next chance, i.e. once someone's in range);
  the Drum Roll has its own button (see Skills). **[Prototype]**
- **Options page** (the Options button, top right, any time): three rows, Sound (master), Music and
  Sound effects, each with an on/off checkbox and a volume slider (0-100%). Settings are remembered
  between sessions. Opening it during a set pauses the set. Keys M and N still toggle music and effects. **[Prototype]**
- **Show FPS** (Options, on by default, remembered): frames a second in the bottom left corner of every screen, averaged over half a second. **[Prototype]**
- **Each sound** (Options > "Each sound..."): a tick box for every sound the game makes, to switch them on
  and off one at a time and pick out what's playing. Music: guitar chords, and the beat's kick, snare,
  hi-hats, ride and crash, tom fills, and rim/brushes/shaker. What you play: attacks (melody notes, or the
  drummer's counted hi-hats), crits, Power Chord / Drum Roll, Chain Chord / Cymbal Crash, Flam, and the
  coin clink for tips. Remembered between sessions. **[Prototype]**
- **Save and load** (one save slot): the Options page has a **Save game** button (not during a set, and not
  before the game has started), which writes everything about the game to `musicworld-save.json` in the
  player's data folder, replacing any earlier save: name, gender, instrument, day and time, cash, fans,
  energy/food/sleepiness, known styles, xp and powers, jobs and shifts, fines, inventory, permits and
  newspaper clippings. The start screen shows **Load saved game** with a one-line summary (name, day and
  time, cash, fans, when it was saved). Loading puts you at home if you saved there, otherwise on the map,
  playing the style you had selected. **[Prototype]**
- **Quitting** (Options page): **Quit to main menu** drops the game in progress (even mid-set) and goes back
  to the start screen, where you can start a new busker or load the save. **Quit game** closes the game (stops
  Play mode in the editor). Both need a second click within 3 seconds, since anything not saved is lost. **[Prototype]**
- The start screen has an **Exit** button (top right) that closes the game straight away. **[Prototype]**
- Vocals, more instruments, recorded songs, sound effects. **[Later]**

## Hero level and attributes (trial)

Playing earns the hero experience, experience raises their level, and each level gives **5 points** to spend on attributes, each 0 to
100 (100 is best) and shared by every style: seven general ones, and one for each instrument. Nothing else raises an attribute. A new hero is level 1 with 5 in each. The attributes replace
the damage and speed that style levels gave. **[Prototype]**

| Attribute | What it gives | At 5 | At 100 |
|---|---|---|---|
| Timing | Critical chance; for drummers, fewer hits that slip behind the beat (none from 55) | 5% crits, 40% late | 19.5% crits, 0% late |
| Power | Damage: +1% a point (+0.6% for drums, whose bombs hit groups) | x1 | x1.95 (drums x1.57) |
| Rhythm | Speed: +1% a point | x1 | x1.95 |
| Stamina | A set uses less energy (-0.4% a point); nothing else changes, and you're still worn out below 20 energy | 20 energy a set | 12.4 energy a set |
| Songwriting | Only songs: +0.3 quality a point on new ones, and +1 on each polish for every 25 points | +1.5 quality | +30 quality, +4 a polish |
| Creativity | Only songs: +0.08 quality on new ones for each point above 5, and the chance a new one is a catchy one, which raises its hidden potential by 20-40 | +0 quality, 5% | +7.6 quality, 43% |
| Charisma | Bigger tips (+0.5% a point) and a chance that someone won over without a crit becomes a fan anyway | x1, 0% | x1.48, 9.5% |
| Guitar, Bass, Keyboard, Drums | Damage and speed on that instrument only: +0.6% of each a point, on top of power and rhythm | x1 | x1.57 each |

- **Experience in a set:** 1 for each note or bomb that lands (less as rhythm or the instrument's attribute speeds the hero up, so speed isn't the only way to level quickly;
  a bomb that hits several people counts once, so both instruments level at the same pace), 8 for each person won over, 5 more if they
  become a fan, and 20 for playing right to the end. About 110-160 a set.
- **Experience elsewhere:** practising a style at home 40 + 2 x the hero's level (as well as the style's own xp), a lesson at the music store twice
  that, writing a song twice that, polishing one once. Mastered styles can still be practised for hero xp.
- **Levels** need 50 + 90 x level xp: 140 for the first (a set or so), 500 at level 5, 950 at level 10. So about level 5 after ten sets and level 10 or 11 after
  forty (half the earlier speed, which felt too quick). That's about 50 points in forty sets, so a hero has to specialise.
- **Spending:** one **Practise** button on each attribute's card, at home or on the profile. A press spends one point, takes **30 minutes** of the hero's day (shown on the
  button) and adds 1. It uses **3 energy** at home and **5** anywhere else, also on the button (an hour of it is 6 or 10, next to 5 for rehearsing a song and 10 for practising a style, both at home). It can't be done on low energy (under 40): the buttons say "Too tired, rest first" and the points keep. Hunger and sleepiness build as usual and permits can run out. It can run on past midnight. If the Town Hall, Job Centre or music store shuts meanwhile, you're back on the map. Unspent points are kept. A "Level up!" badge shows on the left of the
  screen while there are any (not during a set, or at home where the cards show them), and opens the profile. Points can't be taken back.
- **Instruments:** only the attribute of the instrument being played counts (its card is outlined). A hero can only practise an instrument they own, the
  value is kept when they switch, and a second instrument starts at 5. A point here gives a little more in all than one in power or rhythm, but is no
  help on any other instrument.
- **Styles** keep their levels, but a level now only makes for better songs (see Songwriting). Crowds still have favourite styles.
- **Options > Style bonuses too** (off by default): style levels give damage and speed as well, on top of the attributes, to compare the two ways to play.
- **Old saves:** one from before attributes turns all its style xp into hero xp, with the points to spend. One from the attribute trial before levels
  keeps its attributes, at the level that gives that many points. Attributes added since a save start at 5.
- **Test mode** starts at the top level with every attribute at 100.
- Adding an attribute: a new HeroAttribute (at the end), its AttributeDef and what it does (Attributes.cs).

### The band

- **Finding players:** the Market Square, the music store and the Student Union each have a notice board ("Find a band" on their screens). An ad asks for
  one instrument the band is without, stays up for 7 days, and there can be one on each board. The first answer comes within a day and the rest within 4.
  The market gets 3 answers from all sorts, the store 2 from better players, the union 4 from 18-25 year olds who are mostly beginners. A higher level hero
  hears from better players. In test mode everyone answers at once. **[Prototype]**
- **Joining:** answers show on the band page, opened from the map's band button (with a count of new ones), and can be accepted from anywhere. The band is
  the hero and up to 3 others, one for each instrument. The one playing the hero's own instrument adds hits but no extra backing part.
- **The Your band screen** has a tile for the hero first, then one for each member, then the notice boards. The hero's opens their level, meters, attributes and
  skills, where points can be spent, with a button to the full profile.
- **The band's name** is typed at the top of that screen (up to 24 characters) and can be changed any time. It's saved with the game and used in the band
  button's tooltip and the set summary. Until there's one they're just "your band".
- **On the map** each member has their own character, in a row under the hero's pin, and they follow the hero about. Clicking someone's card (bottom right)
  or their character takes them over: clicks on places then send them there, on foot or by train (their own fare), and the time passes as it does for
  the hero. A second click opens their page; the hero's card or character gives control back to the hero. **[Prototype]**
- **Sent somewhere alone** a member stays there until they're sent back, the hero turns up, or the hero sleeps (everyone's home by morning). They can go
  into the Town Hall and the music store and spend the hero's money, but can't take the hero's lessons. At home they rest better; they miss meals the hero has at home.
  A set starts without anyone who isn't there. The briefing says who's missing and can call them over, which takes as long as the furthest one's walk.
- **Trial: pause and give orders.** With a band, the clock stands still on the map while the player tells the hero and each member what to do, in the
  card at the bottom: click a person, then a place to go (a right click still offers the train), and what to do there or here (rest till fresh, eat, practise,
  wait). Each one's way is dotted in their own colour. **Play** runs the clock and everyone gets on with it at once, 10 game minutes a second while anyone's
  walking and 40 when nobody is. It stops when an order's done, when someone gets hungry, tired, ill or unhappy, when it's time to set off for a permit, or on
  Pause. Someone on the road gets to where they're going before starting on a new order. Members act whenever time passes, so they carry on while the hero
  plays, works or practises. Practising takes them 30 minutes a point, lunch in town 30 minutes and £2 of their own, a hot meal at home an hour. **[Prototype]**
- **Trial: habits.** A member with no orders follows their habit, changed on the same card or their page: *stay with the hero* (the default: they come back to the
  hero after an order), *practise, then rest* (at home, spending points on their own instrument first) or *rest and eat* (at home). Those at home feed themselves
  and need calling over for a set; once called, they stay till it's been played or the hero moves on. **[Prototype]**
- The trial is `Core/BandOrders.cs`, `Core/BuskingSession.Orders.cs` and `UI/BuskingHUD.Orders.cs`; `Career.BandOrders = false` puts back one journey at a time.
- **Setting up:** the player places the hero, then each member playing the set, one after another (their cards sit above the tray; click one to move
  them). They stand within 3.5 units of the hero, off the paths, props and queues, and move with the hero. Anyone not placed when the set starts finds a
  spot beside the hero. Each venue remembers where they stood. Members add no setting-up time. **[Prototype]**
- **In a set** they stay where they were set up, each with their instrument's own attack (notes, a cone, chain lightning or bombs), aimed at whoever
  the player clicked on, or the nearest person. The backing music gains each member's part. The parts are balanced so every
  instrument can be heard, and the drummer's Drum Roll sounds on the drums. Hits they land give the hero no experience;
  people they win over count as the band's.
- **Money:** each member has their own cash. Their cut goes in, and their lunches and their own train fares come out (the hero makes up any shortfall).
  The band also has shared cash: a share of every set's tips goes in (10% at first, 0 to 50% on the band page, never more than the cuts leave), and it pays
  for permits and entry fees before the hero's own cash does. The hero can put £5 in or take £5 out. The hero's cash stays separate. **[Prototype]**
- **Tips:** each member takes a cut at the end of the set, shown on the set's summary. In simulated sets a guitarist with one member alongside wins over about 1.6
  times as many people as alone, and 3 to 3.5 times with a full band.
- **Members are like the hero:** each has the same meters (energy, food, sleepiness, happiness, health, inspiration), attributes (the general ones and their own
  instrument's), levels and skills, all by the hero's own sums. In a set they hit 0.28 times as hard as the hero would with the same attributes. They earn
  experience for what they do in a set and get 5 points a level, which the player spends with Practise. That's done in their own time: it takes 3 of their energy
  and none of the hero's day, and not on low energy. A drummer learns the Drum Roll at level 2, plays it by themself when it's charged, and gets better with use.
  Charisma counts for the people that member wins over. A third of each member's songwriting, creativity and inspiration goes into a new song's quality.
- **Looking after them:** the band eats when the hero eats at home, and rests and sleeps when the hero does. They get 8 energy an hour back in their spare time.
  The player can also buy one of them lunch (£2, food +25). Out of energy in a set, a member nods off while the rest play on.
- **Managing them:** on the band page the player sets each member's cut (5% to 30%; they expect 15%), sits them out of sets (they rest, but don't like it if they
  were fit to play) or lets them go. Their cut sets where their happiness settles: 25 on 5%, 60 on 15%, 75 on 30%.
- **At a glance:** a card for each member sits bottom right on the map and during a set, with their face, what they play or are doing, and their energy, food
  and happiness. It's outlined in red when they need something, and on the map a click opens their page.
- **Leaving:** a member whose happiness falls under 30 says so, and leaves 3 days later unless it gets back to 40. One whose health runs out leaves at once. The map's
  band button shows "!" when someone needs something and "+" when someone has points to spend.

### Skills

Skills are set off by the player during a set; they never go off by themselves. Reaching a level brings one for free, and only for its
instrument. The hero starts out terrible at it: each skill has its own value, 0 to 100, that starts at 5 and only goes up by using it. **[Prototype]**

| Skill | Who | Learned | Key | Recharge |
|---|---|---|---|---|
| Drum Roll | Drummers | Level 2 | Space | 15 s (a set has room for 4) |

- **Drum Roll:** a 0.8 s roll, then always **4 small bombs** at one person (the one clicked on, or whoever's nearest). Normal hits carry on meanwhile.
  - Each bomb lands clean with a chance of 19% at 5 up to 100% at 100. A clean one lands close round the target and does 21% of a normal hit (45% at 100),
    less the further it's thrown, like any bomb.
  - A fumbled one is grey, does half of that and lands 1.2-2.4 units wide, so it mostly misses. Low skill also makes the strokes and throws uneven.
  - "Perfect roll!", "Good roll", "Rough roll" or "Messy roll" pops up with the skill gained.
- **Getting better:** each use adds 1.5 at first, down to 0.4 near the top: about 40 uses (10 sets) to 50 and 115 (30 sets) to 100.
- **On screen:** a button at the bottom left (name, key, skill, seconds left and a bar that fills); it's greyed out while recharging or with nobody in range. A
  card tells the player about a new skill once. The profile shows how good they are, and the set summary what they gained. Instruments with no skills show nothing.
- **Balance (sim, 40 sets, used whenever it's ready):** a drummer wins over about 4.1 people a set with it and 3.6 without (+14%). A guitarist wins about 2.3.
- An old save starts the skill at 5; a drummer already past level 2 has it straight away.

## Songwriting

The busker writes their own songs at home and plays them in sets, which shows which ones are hits.

- **Writing** (Home > Songs): pick a name (typed, or "New idea" for a suggestion that fits), a known style and a mood. It takes
  3 hours and 15 energy. Quality (1-100) is 20 + 1.5 x the style's level (up to 30) + 0.3 x the hero's songwriting (up to 30) + a little for creativity (up to 7.6), plus or minus a little for inspiration (-9 to +6), give or take 12: 11-35 for a new hero, 76-100 with all three at the top. **[Prototype]**
- **Condition:** writing in poor condition makes the song worse, by a share of its quality: energy under 40, food under 30, sleepiness from 60 and
  health under 50 each take 5% at the mark on their meter, rising to 15% at the very end. They add up, to 40% at most. Happiness doesn't count, and
  polishing and rehearsing aren't affected. The Songs page shows the cost and the reasons before writing. **[Prototype]**
- **Inspiration** (0-100, starts at 60): how full of ideas the hero is. Shown on the profile and the Songs page. **[Prototype]**
  - **Playing raises it, by venue:** counting today and the two days before, the first set at a venue gives +10, the second +5 and
    the third +2. After that it's worn thin: the fourth takes 4 and each one more takes 8. The 3 days is one number
    (`InspirationDays`). A set shorter than an hour gives a share of its gain; one stopped by the police or by falling asleep gives none.
  - **No more than two in a row:** the third set in a row at one venue takes 4, the fourth 8, and the fifth and later 12 each, over any number of
    days. Playing anywhere else ends the run, and so does 3 days away. It applies to everyone, except while only one venue is open to them.
  - **Few venues open:** while fewer than 4 venues are open to the hero, going back after playing somewhere else never gives less than +5.
  - **A day without a set** takes 10, counted at midnight. (A set counts for the day it starts.)
  - **Writing a song uses 25**, or whatever's left. It never stops the hero writing. Before it's used, it changes the song's
    quality by 0.15 for each point above or below 60: -9 with none, +6 when full. Polishing and rehearsing neither use it nor depend on it.
  - The last-set card says how it changed and why ("3rd set in a row here", "played here 3 times in 3 days"). The map's tooltip for a venue played in
    the last 3 days says what the next set there would do.
  - Balance: someone playing three sets a day around their nearest venues and writing every other day writes songs of the same quality as
    before (about 23.5 on average for a new hero, 23 without inspiration). Always at one venue: 14.4. Always moving on: 28.9. With only 2 or 3 venues open,
    moving on after two sets keeps it at 28-29; three sets a day at one place, a different one each day, gives 19-25.
  - It's separate from creativity, an attribute that also raises quality and gives a new song a hidden chance of being a catchy one. A save from before inspiration starts at 60.
- **Polishing:** 2 hours and 10 energy adds 5-9 quality the first time, 2 less each time after, plus up to 4 from songwriting, up to three times a song. **[Prototype]**
- **Rehearsed** (0-100): how well the hero knows a song. A new one starts at 0. An hour's rehearsal at home (5 energy, on the Songs page, not under 40 energy) adds 20, and playing it
  in a set adds 3 for each full 12-second turn. It never fades. **[Prototype]**
- **Moods:** Cheerful (best 6am-12pm), Rebellious (12pm-5pm), Romantic (5pm-9pm), Wistful (9pm-6am). At its best time a song's
  popularity grows 1.5x as fast. **[Prototype]**
- **The set list:** up to 6 songs, over all styles, switched in and out on the Songs page. A new song goes in if there's room. During a
  set the current style's songs take turns, 12 seconds each (five to a full set). With one song it takes turns with a cover;
  with none it's all covers. A pill under the meters shows what's playing. **[Prototype]**
- **Popularity** (0-100): each person won over while a song plays adds 0.4 + quality/100, x1.5 if they love the style, x2 if they
  become a fan, x1.5 at the mood's best time. People won over grudgingly add nothing; the reporter counts as a new fan who loves it. Growth slows as the song nears its hidden
  **potential** (quality give or take 25, and 20-40 more if it was a catchy one: 5% of songs for a new hero, up to 43% with creativity), so only playing it shows how big it can get. Steps: Unknown, Getting noticed (10),
  Local favourite (30), Hit (55), Classic (80); reaching one pops up over the busker. The last-set summary lists each song's gain. **[Prototype]**
- **Bonus:** while a song plays, hits do up to 5% more for its quality and up to 5% more for its popularity and up to 5% more for how
  well rehearsed it is. It's the same for guitar
  and drums, so their balance doesn't change. Covers get nothing. **[Prototype]**
- Songs are kept in the save. The music itself still comes from the style, so songs in one style sound alike for now. **[Prototype]**
- Recording at a studio, albums of 4-8 songs, selling CDs at sets and in the music store, reviews in the paper. **[Later]**

## Passers-by

- Walk along the street past the busker. Each has a resistance bar (their "defence") that only shows above their head once your music first hits them. **[Prototype]**
- People walk round scenery, never through it: every solid prop (benches, trees, lamps, bins, stalls, flower
  beds, ticket booths, vending machines, pillars, signposts, picnic tables, barrels, the rope, the pub's bar,
  tables, stools and amp) has an oval footprint on the ground. Props too close together to walk
  between (a table and its stools, two crates) count as one. Along the street, walkers look a couple of metres ahead
  and move over in good time to the nearest clear line past anything in their lane. Going to a seat, they come round
  to its side of the table or bench and straight in, and getting up they step out the short way. Dogs go round props
  too, and sit beside their owner's bench. Other people are not obstacles. **[Prototype]**
- Each has a level, 1-20, shown above their head ("LV 3", hidden once they're won over; police and returning fans have none). **[Prototype]**
  - Level = 1 + a fifth of the sets you've played (was half: they climb slower now the hero does too) + 1 per 5 fans the venue needed to open, give or take 1, rounded and capped at 20. The Market Square is the easy starting spot: its people are never above level 3.
  - Their resistance ("hit points") = 18-30 x (1 + 0.45 per level above 1) x the venue's resistance multiplier (the reporter's x their toughness on top).
    On top of that, your hits do 20% less for each level they are above the hero (x0.8 each: about half at 3 levels, a third at 5). At the hero's level or below, nothing changes.
    This replaces the old +35% per set played, so the crowd stops getting tougher at level 20.
  - Higher-level people tip more: about 50p at level 1, 70p at level 3, £1 at level 5, £1.90 at level 10 and £4.50 at level 20 (£0.50 + £0.10 a level + £0.006 x levels squared, above level 1), times the venue's tips.
- **Countdown:** big numbers near the top of the screen count down a set's last five seconds: 5, 4, 3, 2, 1. They wait while the game is paused and go if
  the set ends early. **[Prototype]**
- **Falling asleep:** if energy reaches 0 during a set, the busker nods off where they stand: the music stops, Zs drift up from their head for 4 seconds, and
  the set ends early. They keep the tips, fans and experience earned so far (not the bonus for finishing a set), the clock moves on by the time played,
  and the last-set card says they ran out of energy. A set needs 5 energy to start and uses about 20, so it can happen to anyone who starts tired. Sitting on
  the folding chair gives energy back, so sitting down in time keeps the set going. **[Prototype]**
- **Already about when a set starts** (outdoors): the street isn't empty while you wait. Groups are already part-way along it, walking, as many as would be about at this venue and hour: the start-of-set arrival rate times how long it takes to walk past (about 2 groups, 3-4 people, at a quiet venue; up to 6 groups, about 12 people, at a busy one; a quiet Docks with no ship has 0-1). They're spread evenly along the street, never on top of the busker, and none is listening or tipping yet; new arrivals follow as usual. Indoors, the regulars are already in (see the pub). **[Prototype]**
- Walk by in groups of 1 to 4 (mostly singles and pairs). A group walks together and usually shares a
  taste: each member has a 75% chance of leaning towards the group's style. They walk at the pace of the
  slowest member (so a commuter waits for their grandad). **[Prototype]**
- Groups act together: when one member is won over and stops to listen, the whole group walks over
  and stands with them. The others still have to be won over one by one (they stay hittable while
  waiting). **[Prototype]**
- **Leaving together:** a group stays or goes as one, at the pace of its slowest member. Friends who have heard enough wait for those still listening. A listener
  who gets bored with the style takes the whole group with them ("I've had enough", "Let's go"), unless a friend who stopped to listen loves what's playing: then
  they wait for that friend. Only fans stay behind, to the end of the set. **[Prototype]**
- **Music they like:** walking past a style they like (the gold border), someone slows down a little (x0.8) and their group with them. If anyone in the group
  can't stand it, that wins. **[Prototype]**
- **Music they can't stand:** hit with a style they dislike, someone on their own hurries on at x1.6 speed. In a group, everyone drops what they're doing
  and speeds up a little together (x1.3). If the group is already with the busker they all go, unless a friend listening loves the style. A listener
  gives up on a style they dislike three times as fast. Switch style and walkers calm down to a normal pace. They can still be won over. Not in the pub,
  where nobody leaves because of the busker. **[Prototype]**
- **What they think of each style:** everyone has a value from 0 to 100 for every style. Above 70 they like it, below 30 they dislike it, and 30-70 is
  neutral, so someone can like or dislike several styles, or none. It's hidden until they're first hit (a returning fan's is known). **[Prototype]**
  - The values belong to the person and can change during a set: their border, pace, face and group follow at once. Nothing changes them yet; later,
    skills may. **[Later]**
  - The values aren't shown: the taste border, damage numbers and what people say give them away. **[Prototype]**
  - New people lean towards one style (likelier a style the venue favours): 85% like it, and the rest are neutral about it. Each other style is disliked
    by a third of them and liked by 5%. That averages one style liked and one disliked each. **[Prototype]**
  - Matching genre: music hits harder (x1.5). Other genres: weaker (x0.7). **[Prototype]**
  - Feedback: damage numbers are gold for a critical hit, green when they like the style (and bigger), red when they dislike it, and grey for an ordinary hit. **[Prototype]**
- Resistance reaches zero, so they're "defeated":
  - They stop and join the crowd to listen. Some give a small tip: 30% at level 1 and 5% more a level, up to 80% (20% more, up to 95%, if they like the style), and always if they become a fan. **[Prototype]**
  - They say something in a speech bubble, like "That's interesting". **[Prototype]**
- Defeated by a critical hit: they become a fan and say "I LOVE THIS!". **[Prototype, with a heart marker]**
- Fans stay until the end of the set, never get bored, and stay even if their group wanders off. **[Prototype]**
  When friends leave a fan behind they have a quick exchange: the fan says "I'm going to stay and watch",
  a friend replies "See ya!". **[Prototype]**
- Listeners who don't like the current style get bored and walk away ("Not my thing..."). **[Prototype]**
- **Styles they dislike:** hits in one do x0.35 (neutral styles x0.7, liked ones x1.5), and they
  moan about it ("Ugh, not this...", "Turn it off!", at most every 4 s). Once they've been hit, they get
  a black border while it's playing (see Taste border below). **[Prototype]**
- **Bombs grow with power:** a drummer's bombs are drawn bigger the harder they hit: (1 + 0.25 x Bigger Drums
  level) x the style-level bonus x the power's own scale, to the power 0.4, kept between x0.75 and x1.9.
  **[Prototype]**
- **Taste border:** once someone has been hit (the hit reveals their taste; a returning fan's is already known),
  while the busker plays a style they like they have a gold border all round them, and while it's one they dislike a
  black one (fading in and out as the style changes; none for the other styles). Officers don't
  have one. So after a hit, switching styles shows who likes what. **[Prototype]**
- Listeners enjoying a style they like stay much longer (their listening time runs at about a third
  of the speed), and if they enjoyed it for a while they may tip their usual amount again when they leave (8%, fans 35%). **[Prototype]**
- Tips are small change: by the person's level (see above), times the venue's tip
  multiplier, x1.5 for a style they like and x1.5 on a crit. In simulated sets a new hero earns about £3 a set
  (it was about £7), and one with 30-40 sets behind them about £4 (also about £7).
  Each tip then varies by up to 20% either way, to the nearest 5p, so cash and tips are shown in pounds and pence (£12.50). Prices, wages and fines are whole pounds. **[Prototype]**
- Not won over in time: they walk straight past and are lost. **[Prototype]**
- Fans can be fans of more than one performer. **[Later, needs rival buskers]**
- Returning fans who seek you out at later sets. **[Later]**
- Every passer-by has a hidden name, age, gender and agenda (commuting, shopping, lunch break,
  sightseeing, meeting friends, errands, dog walk, afternoon stroll). **[Prototype: hidden from the
  player, shown in the Unity Hierarchy for testing]**
  - Agenda changes behaviour: commuters walk fast and have little patience for the wrong style;
    sightseers and strollers walk slowly and are patient. People over 70 walk a little slower.
  - Where the street has doors (the Market's shops, the Riverside's pubs), people on a lunch break,
    errands or shopping often (60%) head for a door further along and go inside, vanishing from the
    street (counted as walked past). Friends meeting up sometimes do (20%), others rarely, commuters
    never. The group goes in together; winning them over first stops them. **[Prototype]**
  - Every passer-by enters with a destination and remembers it: a shop or pub door, or the far side
    of the street. If the busker stops them, when they leave (bored, done listening, or following
    friends) they carry on to that same destination: back to their door, or on in their original
    direction, drifting back into their lane. **[Prototype]**
  - Dog walkers bring a dog on a lead (random coat colour and size). It trots at their heel, faces
    the way they're going, sits and wags while they listen, and goes through doors with them. **[Prototype]**
  - On the way to their destination a group may stop at some scenery, together, then carry on:
    sit on a bench (or picnic table) and eat a sandwich, admire a tree, put litter in a bin, look in
    a shop or pub window, browse the fruit stall, or get a drink from the vending machine. Sometimes
    with a little speech bubble. The chance and the choice depend on the agenda: lunch breaks go for
    benches, shoppers for windows and the stall, sightseers and strollers for trees, dog walkers for
    trees and bins, commuters rarely stop. The music can still win them over while they're stopped. **[Prototype]**
  - Benches and picnic tables seat 3, one person per seat, shared between groups. Anyone who can't
    get a seat stands at the end of the bench and grumbles ("I'll stand, shall I?"). **[Prototype]**
  - Trees have trunks and stand well away from the shop windows (in the Market they're on the near
    side of the square). **[Prototype]**
- **News reporter**: a special passer-by (about 1 set in 3, partway through; **in test mode every set**; either way, no more
  that day once one is won over). Men or women,
  working age, in a trench coat and a hat with a press card. They walk straight to the busker, stand to
  one side with a notepad and scribble ("Hmm, interesting...", "Local talent...") for 20-24 seconds,
  then walk on. **[Prototype]**
  - They're a **mini boss**: their defence bar is 8x an ordinary passer-by's. Only the style they like (they always like just one)
    really gets through: any other style does half its usual (already reduced) damage. Stop playing to them
    for 1.5 seconds and they lose interest: the bar fills back up at 4% a second. They don't tip. **[Prototype]**
  - While they're listening, a boss bar at the top of the screen shows "THE DAILY STRUM · reporter <name>",
    how much is left to win them over and how many seconds until they leave. **[Prototype]**
  - Balance (simulated, no upgrades, playing straight at them): first set with their favourite style, won in
    about 8 seconds; with any other style, never. After 4 sets (tougher crowds), about half are won without
    upgrades. Other passers-by pull the auto-aim away, so click to focus the reporter. **[Prototype]**
  - Win them over before they finish and they're delighted ("Front page material!"), get a heart,
    and leave happy. If not, they leave disappointed ("Hmm. Not much of a story."). The set summary
    says which. **[Prototype]**
  - **The newspaper**: a happy reporter files a story in the local paper, *The Daily Strum*. The paper
    comes out at **6am** the next morning: a folded-paper icon with a "NEW" badge bobs at the top left on every
    screen (map, home, Town Hall, venues, even during a set, where it sits a little lower) and stays until it's
    clicked. Reading it mid-set pauses the set. Click it
    to open the front page: masthead,
    date, a headline and story written from how the set went (venue, style, listeners, tips, new fans,
    a passer-by quote), a black-and-white "photo" of the busker and the reporter's byline. "Put the paper
    down" files it in your clippings. One story a day at most. **[Prototype]**
  - **What the story does**: it brings out readers who like the style it was about (the style you played most
    that set). From the morning it's printed, for 3 days (full strength, then 2/3, then 1/3), up to 40% of
    passer-by groups come for that style, and there are up to 30% more people about. At the venue the story was
    about it's 1.5x as strong (60% of groups, +45% people). The venue screen says "In the paper: your Rock story
    is drawing Rock fans out" with the numbers, and the in-set hint shows "In the paper: more Rock fans about".
    Sim: Rock groups at the story's venue went from 21% to 69% the day it was out, 39% two days later, back to
    normal after three. **[Prototype]**
- **Police officer on patrol**: rare (1 set in 4, arriving at a random point in the set). A uniformed
  officer (peaked cap with badge, hi-vis stripe, always in uniform trousers, never a dress) walks the beat slowly along the street in the busker's lane,
  keeps to their lane, then cuts across to the **permit ticket** by the guitar case, leans over to check it
  ("Let's see this permit...", then "All in order. Carry on!"), or, with no ticket there, "Where's your permit?"
  then "No permit? That's a £10 fine."), straightens up and walks on.
  - **The permit ticket**: when you play with a permit, a little cream ticket (coral stripe, green stamp) sits on
    the pavement just right of the guitar case for the whole set. Without a permit there's no ticket. **[Prototype]** Your music doesn't work on them, and they don't tip, join the crowd or count as passers-by.
  The whole visit takes about 25 seconds. **[Prototype]**
  - Ideas for later: being moved on, bigger fines for repeat offenders, or an officer who can be won over
    and turns a blind eye. **[Later]**
- Gender and age change how people look (busker included): women have longer hair and sometimes a
  dress (with an A-line hem, widest at the bottom); men have short hair and sometimes a beard or, when older, a balding head; teens are smaller;
  hair greys from the late 50s; people over 72 are a little shorter and carry a walking stick. **[Prototype]**
- Revealing profiles (e.g. on fans), music critics, agendas with goals (a date, a party booking). **[Later]**

## The crowd

- Listeners gather in a half-circle in front of the busker. **[Prototype]**
- The crowd slows down people walking past it, giving the music more time to win them over. **[Prototype]**
- Bigger crowds attract more attention (bonus tips, more passers-by stopping). **[Later]**

## Skills and attacks

**Design rule: guitar beats drums against one person; drums are the area attack, and both progress at about the same pace.** Both hit at the same rate and get the same style-level bonus, so at every level a guitar note hits one person for the full hit (8 at Lv 1, 6.4 while walking) and a drum bomb for less (6.4 in the middle of its blast, 2.8 at the edge, less thrown far, and 60% off the beat, which 40% of hits are at Lv 1, none from Lv 11). A bomb catching two people near the middle beats a note. A rough simulation of full sets (quiet, medium and busy venues; style Lv 1, 6 and 12 with matching set counts; real spawn rates, group sizes, walking speeds, ranges, flight times, crowd slowing and groups following a won-over friend) put drummers at 80-150% of the guitarist's win-overs per set, about 105% on average (before: 0-1%, as bombs mostly missed walkers). Keep it that way when tuning either.

**Powers removed (for now):** every power is switched off (the Drum Roll is back as a skill, see Skills), so each instrument has only its main attack: the guitar's single notes (auto-fired at the nearest passer-by, or the one you click) and the drums' bombs (each hit lobs a bomb at the target, weaker at the edge of range). Gone with them: Louder Amp / Bigger Drums, Faster Strumming / Faster Sticks, Stage Presence, Power Chord / Drum Roll, Chain Chord / Cymbal Crash and Flam; skill points and the skill tree; power lessons at the music store; practising powers at home; the "Level up!" badge; the power cooldown cards and hints during a set; and the Upgrades and Skill points columns on the profile. Styles, their levels (+5% damage and +5% speed a level), style lessons and style practice stay. Levels learned in an old save are kept in the save but count for nothing (Career.PowersRemoved). The sections below describe the powers as they were. **[Prototype]**

| Skill | What it does | Status |
|---|---|---|
| Single note | Auto-fires at the nearest passer-by in range | **[Prototype]** |
| Power Chord (area) | Every 5 s, hits everyone in range at 0.3 + 0.14 x level of a note's damage (0.44 at Lv 1, 1.0 at Lv 5; nerfed from 0.4 + 0.2 x level) | **[Prototype, as an upgrade]** |
| Slow | Mesmerising riff that slows passers-by | **[Later]** |
| Chain Chord | Every 6 seconds (slower when tired or walking), a big note hits the nearest passer-by for 100% of a note's damage (+20% per level), then jumps to the nearest other passer-by within 3.5 units for 70% of that. "CHAIN CHORD!" and "CHAIN!" pop up. To make it easy to follow, the chain note is bigger with a glowing halo and leaves a trail of sparks, each chain hit flashes a ring burst, and a jagged arc of light flashes from the first listener to the second as it jumps | **[Prototype, as an upgrade]** |
| Focused solo | Heavy single-target hit on the toughest passer-by | **[Later]** |

## Economy and upgrades

- **Tips** (cash) pay for permits and lessons; powers use skill points plus either a paid lesson at the music store or hours of free practice at home. Equipment later. **[Prototype]**
- **Jobs** top up cash. The **Job Centre** is a pin on the town map, a brown leather briefcase with a gold clasp on a teal square (Mon-Fri 9am-5pm, Sat 9am-1pm, Sun closed). **[Prototype]**
  - You get hired at the Job Centre. Each job has its own workplace somewhere in town and fixed shifts each week **[Prototype]**:
    | Job | Workplace | Shifts | Pay a shift | Energy |
    |---|---|---|---|---|
    | Dock worker | Harbour Docks | Mon, Tue, Thu 6am-12pm | £45 | 45 |
    | Washer-up | Corner Café | Wed, Fri, Sat 11am-2pm | £21 | 25 |
    | Shelf stacker | Supermarket | Mon, Wed, Fri 7pm-10pm | £24 | 30 |
    | Parcel sorter | Sorting Office | Tue, Thu, Sat 7am-10am | £22 | 25 |
    | Library assistant | University Library | Mon, Wed 1pm-5pm | £28 | 20 |
    | Bar back | The Ferry Inn (Southbank) | Fri, Sat 6pm-11pm | £35 | 35 |
  - You can hold several jobs, but not two whose shifts overlap. You can quit at the Job Centre. **[Prototype]**
  - Once hired, the workplace appears on the map (with a green dot on a shift day) and your shifts show in the
    calendar. To work, travel there (walking or by train) and start the shift. **[Prototype]**
  - Arrive early and you wait for the shift to start. Arrive late and you're paid only for the time you work
    (and use less energy). One shift a day; you can't work if too tired or starving. Work adds 2 hunger an hour. **[Prototype]**
  - Missing shifts has no penalty yet. **[Later: miss too many and you're let go]**
  - Steady but dull: busking pays better when it goes well, jobs pay the same every time. **[Prototype]**
  - Prototype upgrades: Louder Amp (power), Faster Strumming (attack speed), Stage Presence
    (critical chance, so more fans), Power Chord (area skill), Chain Chord (hits one, then jumps to a second).
- **Happiness** (the busker's, 0-100, starts at 70). **[Prototype]** Each set changes it: +0.5 per listener,
  +3 per new fan, +0.25 per £1 of tips, -0.5 per person who wandered off (kept between -15 and +20), then -8 if
  you got a fine and -10 if the police stopped you. A hot meal gives +6, a sandwich +2. Each hour awake, being
  low on food (-4, under 30), low on energy (-2, under 40, but not while resting), grumpy (-3) or very sleepy (-3, sleepiness 60 or more) wears it down, and they add up; with none of those it drifts 1 an hour back
  towards 60. Below 30 you're **feeling low** (powers -10%); from 75 you're **in great spirits** (powers +5%).
  Shown as a bar at home (ticks at 30 and 75), in the profile, on the last-set card ("Happiness +6 (now 76)"),
  and in the condition pill during a set (see below).
- **Health** (the busker's, 0-100, starts full). **[Prototype]** Each hour awake: starving -5, low on food -2, low
  on energy -1 (not while resting), very sleepy -2, and they add up; fed, rested and alert, +0.5. The profile shows how much happiness and health are
  losing an hour beside their meters, and says when low energy, low food or being very sleepy is why (so does home). Sleep gives +3 an hour, resting at home +2 (resting elsewhere +1), a hot meal
  +3, and playing a whole set worn out costs 5. Below 50 you're **unwell** (powers -10%); below 20 you're **too
  ill** to play (the briefing and map say so). Shown as a bar at home (ticks at 20 and 50) and in the profile.
- **Condition pill:** little meters for energy, food and sleepiness, shown only during a set, under the
  top-left pill. Labels and bars go coral when low. Off stage there's no condition bar: the needs are meters on
  the profile and at home, and the map's warning beside its icons says when you're too hungry, ill or tired to
  play. **[Prototype]**
- **Time left in a set:** the bar under the corner clock empties as the set goes on, with the game minutes left written on it ("12 min left"). **[Prototype]**
- **Energy and food before a set:** the briefing shows each as a bar like the profile's (same colours, with a tick at 40 energy
  and 30 food), its number over it. The lighter end of the fill is what the set will use. Rest sits beside energy and Snack
  beside food. A line above them appears only when the hero is too hungry, ill or tired to play, worn out, tired or hungry,
  or will run out of energy before the set ends. **[Prototype]**
- **Market Square food stalls:** instead of the usual £2 snack kiosk, the Market Square's briefing has a row of
  stalls, cheaper than anywhere else: fruit £1 (+10), pastry £1 (+15), market roll £2 (+25) and a hot pie £5
  (+50, 20 minutes; counts as a hot meal for happiness and health). **[Prototype]**
- **Retiring (game over).** **[Prototype]** If health or happiness drops below 5, the busker retires: once
  nothing is mid-way (a set, walk or time passing), a game-over screen says why ("Worn down and unwell..." or
  "Too miserable to carry on..."), shows days, sets, fans, cash and best style level, and has a "Back to the
  start" button. Below 15 on either bar, the home screen warns you.
- **Fans** unlock better venues **[Prototype]** and better equipment **[Later]**.
- **Fans belong to a venue and come back.** **[Prototype]** Each new fan is remembered (name, look, what
  they think of each style, and their level when they became a fan) as a fan of the venue where they were won over, along with the hour it happened (up to 40 per
  venue, oldest forgotten first; saved with the game). In later sets there, each arrival may instead be one of
  those fans: 5% per fan around at their usual hour (the same hour 1, an hour either side 0.5, any other time
  0.08), capped at 35% per arrival. Each fan comes at most once a set, and a fan made today doesn't come back
  until another day. A returning fan looks just the same, shows
  the heart, greets the busker by name ("Sam! You're back!", "Play my song, Sam!"), comes straight over, always tips (1.5x what someone of their own level gives), and
  stays to the end of the set. In the pub they come in by the door. They count as listeners, and the last-set
  card shows "new fans, N back". Fans in older saves have no level: it's left out of the list until they next come, when they get one. In a test with 4 fans at that hour and 4 at other times, 3 came back in a
  minute's play, all from the right hour.

## Venues and the town map

- Between sets the player picks where to busk on a clickable town map. Every venue can always be visited,
  permit or not; walking there loads its scene. You can **busk anywhere, permit or not**: without a running
  permit the briefing warns "No permit for now" (and says when your permit there is) and the button reads
  "Set up without a permit" (a one-hour set, once set up). If a police officer checks while you're playing
  without one, you get a **£10 fine ticket** (not taken from your cash on the spot): a yellow ticket with a red band
  lands on the pavement left of the guitar case for the rest of the set, and the Last set card says to pay at the
  Town Hall within 7 days. While any fine is unpaid, a **fine
  ticket** is the fourth tile beside the map's Calendar, Go home and Rest buttons (on red once one is overdue): rest the mouse on it for 1 second, or click it, to
  list every fine (where, how much, when it was given and is due, any late fee) and the total. Each unpaid
  ticket sits in the profile's **Equipment** after your items (yellow with a red band, like the one on the
  pavement) showing the amount and the day to pay by ("£10 fine, by Tue, day 8"), or OVERDUE in red. Tickets
  don't use up item slots, and they disappear once paid. At the
  Town Hall a "Pay fines" button beside Back to map opens the **fines desk**: each fine with its details and its own Pay button (greyed out if you haven't the
  cash for it), and a Pay all button with the total (when you have enough for the lot). If a fine
  goes **overdue**, the Town Hall won't sell you permits until it's paid, it goes up by **£1 a day** for every day
  past the deadline (a £10 fine is £12 two days late), and if a police officer checks on you while you have an
  overdue ticket, they **end your set** ("You've an overdue fine. Pack it up!"): the set stops when they finish
  checking, the clock only moves on by the time played, and the Last set card says the police stopped it. Sim: a
  £10 fine given day 1 was £12 on day 10; the officer stopped the set 18 s in (20 game minutes). A "No permit" badge shows during the set. Off peak the street is much quieter (see the opening hours). Early for a
  permit? Choose "Play now, no permit" or "Wait until X and start". **[Prototype]**
- Each venue pin is always in its colour, with a dot at the top right: green if the venue is open (at its peak hours), amber if it's off peak, red if closed (indoor venues only).
  Instead of a number, each pin has a little picture of the place, drawn from plain shapes: a market stall
  (Market Square), a train head on (all four station underpasses), a bandstand (Park), a sailing boat with
  its sails on the mast (Riverside), a neon cocktail glass (Neon Row) and a pint (The Local).
  A venue with fans has a cream badge at the bottom right of its pin: a heart and how many fans are from there.
  Its tooltip says it too ("3 fans from here", or "no fans here yet"). (Fans made before fans were tied to
  a venue aren't counted on any pin.)
  The University takes up only the east side of its block (beside the east ring road and past it); the
  rest of that block is ordinary town. Southbank's riverside (between the river and the south ring road) is
  industrial: warehouses with corrugated or sawtooth glazed roofs and vents, yards stacked with shipping
  containers, rows of storage tanks, and works with tall brick chimneys; the houses are beyond the south ring.
  The town is built up: every space between the roads (apart from the park, the woods, the river and the
  harbour) is paved and packed with rows of buildings, with footpaths between the rows that run out to the road and, in
  wider areas, a footpath right through the middle, so every building can be reached on foot; plus the odd paved courtyard
  with trees or a car park. There are 12 car parks round the town (`CarParkSpots` in BuskingHUD), each in the row along a road, with a driveway across the verge onto
  it and a blue P sign beside it; every bay is the same size (two rows facing a middle aisle, or one row in a shallow plot), and over half have a vehicle parked in them. Any depth left over is a strip of grass and trees, or a building.
  Vehicles are small drawn pictures from above (`CarArt`): saloon, hatchback, estate, sports car, convertible, pickup, van, taxi, police car, bus and lorry, in 11 paint colours (the taxi, police car and bus keep their own). The suburbs and the edges of Southbank are rows of houses with
  small back gardens; a tree-lined riverside walk runs below the river road. District names sit on pale plates.
  Buildings are drawn in a three-quarter, isometric-style view: each has a height, so you see its roof raised
  up with the front wall (with rows of windows) below it and the right-hand wall beside it, each a shade darker,
  outlined, with a shadow on the ground. Flat-roofed buildings stand taller than houses. Newer buildings come in more shapes than plain boxes: L-shapes, U-shapes round a
  little courtyard with a tree, blocks with a taller tower stepped up from the roof, and round towers beside a
  lower wing (parts drawn back to front so nearer ones overlap). The Old Quarter (either side of the west ring road) is older and lower:
  steep tiled or slate roofs in rows, brick chimneys with pots, the odd patch of moss, and walls of timber framing,
  red brick or old stone with small dark leaded windows. A few newer buildings mix in towards the edges that meet
  the town centre and the high street, so it blends into the newer town. The Old Quarter has a church, drawn as one detailed picture in exactly the same view as the other buildings (plan seen
  from above, walls leaning up and to the left), at the map's own scale, and in the Old Quarter's own colours and finish (old stone walls with courses,
  terracotta tiled roofs with a darker ridge, warm brown outlines, small dark leaded windows with pale sills):
  a long nave between buttresses, a transept with a rose window over the door, a lower chancel at the east end,
  and a west tower with battlements, a clock, belfry openings and a slate spire with a gold cross. It stands in a hedged churchyard with rows of gravestones and yews.
  The open ground between buildings is paved in each area's own finish, a small repeating texture laid at
  one texel to a map pixel: cobbles in the Old Quarter, a chequer of big stone squares in the town centre
  plazas, red brick at the University, big concrete slabs with saw-cut joints in the industrial Southbank,
  staggered flags in the suburbs and square slabs elsewhere. The odd open plot is a small plaza: a border
  of darker stone, a tree in a round planter and a bench either side.
  Trees stand up from the ground in the same view as the buildings: a shaded crown of leafy clumps (lit from
  the top left, outlined in dark green) on a short trunk, with a shadow cast down and to the right. Three
  shapes (round, tall oval and conifer) in a range of sizes and shades: mostly conifers in the Woods, dark
  yews in the churchyard, broadleaves in the park, along the river and in gardens, plazas and courtyards.
  Boats are shaded pictures in the same view: a hull whose side shows below the deck, a planked or moulded
  deck, and a cabin, wheelhouse or mast with a furled sail, outlined, with a shadow on the water and a gentle
  bob. A red fishing boat, a white motor cruiser and a blue sailing boat are moored in the harbour; a
  sailing boat passes under the raised drawbridge, trailing a wake.
  Market Square is in the town centre now: a big paved plaza with a stone border on the road's north side,
  with rows of market stalls (striped awnings over counters of fruit and veg), a fountain in the middle
  under the pin, and trees and benches. Its path runs from the plaza's edge to the road.
  The town map is the game's main screen. A venue's street (its scene, passers-by and all) is only built
  when you go to that venue, and is taken down again when you leave for the map; nothing runs behind the map
  or the buildings' screens (home, Town Hall, Job Centre, Music Store, work), which sit on a plain backdrop.
  The start screen, where you choose your first style, still plays in front of a street. The profile (click
  the hero on the map) is a popup over the map, which stays behind it dimmed and not clickable.
  When you're not playing, the town map fills the whole screen (no panel around it). (The parts of the town that never move are painted once
  into a few pictures when the map first opens, and again if you take or leave a job or resize the window; only what moves is drawn each frame.) The town is drawn at a
  fixed size, so a bigger screen just shows more of it. Everything else floats over it and stays visible:
  the top bar (who and where, the timeline, cash and fans, Options), the clock, the newspaper and level-up
  icons and the drag hint. (There's no condition bar on the map: the needs are on the profile.) The map's controls (Calendar, Go home, Rest
  here) sit in a tray under the top bar, joined by the fine ticket while you owe one and by a **red tile for each thing
  stopping you playing**: an empty plate (starving), a medical cross (too ill) or a flat battery (too tired). Below 30 food the empty plate comes up
  first in **amber**, as a warning (you can still play, but slower, and happiness and health drop faster), and turns red at 0. Rest the
  mouse on one for 1 second, or click it, to see what's wrong and what to do; the venue card and the last set's summary go
  below that strip on the left, and popups on the map keep inside the free space, clear of the bars.
  An "Open now" list sits at the top right of the map: every venue you can play at this minute, each with
  a small copy of its pin (colour and icon), when it closes or its peak ends ("peak till 6pm", or "off peak") and how far away it is (or "you're here"), updating as the clock moves. A venue that's busy now has a gold border round its icon: 1.4x or more of an ordinary crowd (its size x the hour x any news story, the same number that sets how many people turn up). Busy venues go to the top, then the rest, with the shortest walk from the hero first in each group; the rows hold still while the mouse is over the list. Venues
  that are open but still locked are left out, with one line at the bottom saying how many. Long names step down a size to fit on one line. Hovering a row
  shows the way there, and after a second that venue's tooltip, as hovering its pin does; clicking goes there, and
  right-clicking offers walking or the train. The list hides while the walk-or-train choice or a set's
  summary is up, and pins under it can't be clicked through it (drag the map to reach them).
  The way in to each place is a narrow path in the local material (gravel in the park, cobbles in the Old
  Quarter, concrete in Southbank's industry, paving elsewhere) from the edge of the road, not its middle, to a
  small square under the place's pin (outdoor spots only). No building stands on a path or square.
  Every place that is indoors is a building of its own, in the same view as the rest of the town, with the
  pin on its roof and a front door (with a step) below it: home is a house, the pubs (The Local, the Ferry
  Inn) are old brick, the docks a warehouse standing out over the harbour on a concrete wharf (fenders and bollards along its edge), and the Town Hall, Job Centre, Music Store, Student Union and
  workplaces modern buildings in their own colours (old stone or timber, like their neighbours,
  in the Old Quarter). Workplace buildings are there even before the job is
  taken; only their path waits. A building never runs onto a road or the churchyard: it stands back behind the pavement. The obvious outdoor spots (Market Square, the underpasses, the bandstand,
  the riverside) keep their open square. **Neon Row** is not in a building: it's a narrow **alley between buildings**, in
  the block just west of the park (at -0.037, 0.56). It runs down from the high street between two pairs of buildings,
  across the little lane behind the shops: dark cobbles, a drain down the middle, bins and crates, and neon signs on
  the walls that glow after dark. The pin sits in the alley and its crowd gathers round it there. The **bandstand's path** is a gravel track, not paving: soft earthy colours, worn grassy
  edges and no outline, curving gently between the trees down to the promenade (joining it with no seam) and
  opening into a round gravel patch round the bandstand. The hero walks along the curve. A second path of the same gravel
  curves up to the park's **north gate** (a stone step between two posts) and on, paved, between the shops to the high
  street, so Market Square is 15 minutes away (was 50). Routes take whichever way is shorter. In the bandstand's own scene
  there's a matching gate in the hedge off to the right, and some of the people strolling by leave through it. **[Prototype]**
  Round towers lean like every other building (their top is up and to the left of their base), so their roof
  sits squarely on the body. Everything stays inside
  its plot, so buildings never spill onto the roads. Houses and terraces have pitched roofs (shaded on one side of the ridge, with
  chimneys, solar panels or skylights); big town-centre and University buildings often have flat roofs with a
  parapet and rooftop air-con units, skylights, water tanks or small roof gardens. Details are fixed per building.
  Roads look modern: dark tarmac with pale kerbs and a dashed white centre line that stops at junctions; the
  the ways in to places are lanes like the ones between the buildings, and the hover route is drawn as red dots with a cream outline.
  Wherever a road meets water there's a modern bridge (a dark deck with a dashed centre line and pale steel
  railings): on the ring roads, the old bridge to Southbank, and a long harbour bridge on the east ring road. The
  west bridge is a footbridge: a narrow wooden deck with white railings and a lamp at each end, reached by
  slim stone-paved walkways (from the west ring road, with bollards, where the lane used to be; and on to the
  south ring, lined with trees and lamps); walking routes use it as before. Both river banks have a promenade:
  stone paving with a white railing at the water, lamps, benches and trees standing up in the same
  three-quarter view as the buildings, and on the north bank the embankment wall showing above the water.
  It runs on past the footbridge's ends (with an opening in the railing onto it), and both promenades are
  walkable: they're part of the road network, so walks can follow the river. It stops at the road bridges. The harbour bridge is also a bascule drawbridge (a seam with yellow warning lines where
  the two leaves meet mid-span, and a slate tower with a red light on each bank).
  The drawbridge opens to let boats through at 9am, noon, 3pm, 6pm and 9pm, for 20 minutes each time. While
  it's up, the map shows the two leaves raised (short stubs with shadows on the water), open water with a boat
  going through, flashing red lights and "Bridge up till 12:20". Nobody can cross it: any walk that would be on
  the bridge while it's up (checked for the minutes they'd be crossing, with 2 to spare either side) goes round
  by the old bridge instead, and the minutes shown are for the longer way. Trains are unaffected
  (a walk from the station at the far end counts from when the train gets in). The bridge on the map follows the time
  shown while walking or waiting. The two centre roads
  now stop at the river road, with no dead-end stubs down to the water. **[Prototype]**
  On a venue's briefing, a **Fans here (N)** button lists that venue's fans: name, age, level when they became a fan, the styles they like and
  when they tend to come by (around the hour they became a fan, from an hour before to two after), sorted by
  time. Anyone due about now (and not made today) is marked "Likely now". **[Prototype]**
- **Fans by level:** on the map, the fan count in the top bar is a button. It opens a chart of how many fans were each level, 1-20, when they became
  one, forgotten ones included. Fans from saves before levels were kept are counted on a line below, so it always adds up to the total. **[Prototype]**
  A coral "P" ticket means you hold a permit that is running now; a grey ticket means a permit there for later.
  The label shows the permit time (or the venue's hours) and minutes away. **[Prototype]**
- The town map is bigger than the screen: it opens on the Town Centre (where today's venues are)
  and can be dragged (hold the left mouse button anywhere on the map, even on a pin or building; letting go after a drag is never a click) or scrolled to explore the outskirts: Suburbs, Woods, Old Quarter, University,
  Harbour and Southbank, with ring roads and bridges. Southbank's blocks are trimmed back to leave grass beside every road, and the ring roads stop at the south ring. These are room for more venues later
  (a venue's MapPosition can be outside 0..1 to sit in the outskirts). **[Prototype]**
- A little figure of the busker (ginger mop, yellow top, dark legs, holding their guitar with the neck angled
  up, all on a cream badge) sits right over the pin where they are, with a small copy of a venue's icon beside them (a venue, the Town Hall or
  Home, a house pin on the map). Clicking somewhere else walks the figure across the map first
  (about 2-8 seconds); then the "Visit" button opens the place. Each time the map opens, the figure fades softly out and back three times over 3 seconds, so you can spot where you are (it starts once the map is in plain view, and setting off ends it). Clicking the hero opens their profile; clicking the small icon, or the pin round them, opens the venue. **[Prototype]**
- **Music store** ("Riff Raff Music"): a lavender shopfront pin with a striped, scalloped awning and a music note in the window, in
  the Old Quarter, just north of the Old Quarter Underpass (see the town layout under Trains). Open Mon-Wed 10-6,
  Thu-Fri 10-8, Sat 9-6, Sun 11-4; greyed out when closed, like the other pins. Inside, the gear is on
  a tab for each instrument (**Guitar**, **Drums**, **Bass**, **Keyboard**), opening on the hero's own instrument (the others can be looked at too); the style lessons stay below both. **[Prototype]**
  - **Both tabs:** folding chair £30 (for sale), busking sign £15.
  - **Guitar:** spare strings £6, guitar picks £2, capo £12, small amp £90.
  - **Drums:** drumsticks £8, drum key £4, practice pad £20, drum stool £35.
  - **In test mode everything for sale is free** (the button says "Free (testing; £30)").
  - **Lessons**: a card for each style. In a style you know, an hour's lesson with a teacher costs £50 + £25 per
    level and gives 60% of a level's experience (twice an hour's practice at home, and it uses no energy). In one
    you don't know yet, it teaches you the style (the only place to learn one). **[Prototype]**
  - **Powers**: a button per style ("N points to spend") opens that style's skill tree here, where each power's
    button is "Lesson $X (1 pt · 1 hour)". **[Prototype]**
  - **Folding chair** (£30), the first item for sale: buying it puts it in your **Equipment** (the profile's
    inventory section, renamed). From then on a wooden chair can be put out while setting up (at first behind and left of the busker's
    spot) at every set. Press **C** beside it to sit down: the busker drops onto the seat (legs tucked), the range
    ring shrinks, and while sitting the music's range is **25% smaller** (5.2 to 3.9) and, instead of the set's
    usual drain of 20 energy, they get back **15 energy per set**. You can't walk while sitting: the movement keys
    do nothing until you press C again to stand. A "Sitting: range -25%, resting" badge shows, and the hint says
    "C: sit on your chair" when you're next to it. Sim: 10 s sitting took energy 50 to 52.5; 10 s standing 52.5 to 49.2 (with the 20-a-set drain).
  - Everything but the instruments and the chair is marked "coming soon" and does nothing yet. **[Later]**
- **Test mode**: a tick box on the start screen, left of the Start button ("Test mode: all open, chain chord,
  £1000"). Off by default. When ticked:
  - **Everywhere is open all the time**: every venue, the Town Hall, the Job Centre and the music store (pins and
    hours say "Open 24h"); permits can be bought for any hour, and all-day permits run 24 hours.
  - **£1000** to start with.
  - **All styles at the top level**: all four styles known at Lv 20. Only **Chain Chord** comes maxed (Lv 5) for every
    style, so it can be tested on its own; the other powers start at 0, with 14 skill points left per style to unlock them.
  - The music store is free, a news reporter comes every set (until one is won over that day; normally 1 set in 3),
    and the police patrol 60% of sets (normally 25%). **[Prototype]**
- **Hero profile**: click the little hero on the town map (a coral ring and "Click for your profile" show on
  hover) to open their profile page. It shows name, age, job and starting style; fans, sets played, cash, news
  stories and styles known; **condition** as a row of five meters with no numbers (energy, food, sleepiness,
  happiness, health; coral when low, faint ticks where penalties start), with any penalties in force (worn out,
  tired, hungry, grumpy, unwell, feeling low) beside the heading; and a row per style: level and xp, damage per note (including the style's level bonus),
  notes per second, crit chance, upgrade levels (Amp, Strum, Stage, Chord) and skill points. The "In a set"
  numbers (damage, notes or hits a second, crit chance) are always what the hero would play with **right now**, with
  how far that is from normal beside the name (green up, red down). Each has an **i** icon: resting the mouse on it
  for 1 second lists what goes into the number (starting value, attribute, mood, energy, hunger, sleep, health), and
  says when low energy isn't affecting it yet (speed drops under 40 energy, everything else under 20). Shared stats: range, crit
  multiplier and the walking penalty. Unlearned styles say where to learn them. The profile also opens from a
  "Profile" button on the Home screen, and has an **Equipment** section: 8 slots, with what the hero owns, instruments
  first in line (the one being played outlined; click another to play it). Each style row's cells and coloured dot are centred in the row. **[Prototype]**
  - More items for the equipment (what they are and what they do). **[Later]**
- Going home (the Home pin or the Go home button) opens the **Home screen**: five labelled bars (Energy, Food, Sleepiness, Happiness, Health, each with its name on the left and value on the right), Rest 1 hour
  (+35 energy; works even with full energy, to pass the time), Sleep till rested (until energy is full and the
  sleep pressure has drained, up to 8 hours; shows how long and when you'll wake; greyed out when fully rested;
  while sleeping, a "Wake up" button stops early and you keep what the time slept gave you), a **Map** button
  (top right, next to Profile) to head out, and the skills shop
  (practice, learning new styles, and upgrades). The practice section is only at home, never on the permit screen before a set. **[Prototype]**
- Each venue has its own look, crowd and taste in music: **[Prototype]**

(For now every venue is unlocked from the start, via `Venue.UnlockAll`; the fan counts below come back when it is set to false.)

| Venue | Opens at | Crowd | Tips | Favoured styles |
|---|---|---|---|---|
| Market Square | 0 fans | normal crowd, slow walkers (x0.65 speed), people level 1-3 | x1 | none, every taste |
| Central Station Underpass | 5 fans | very busy, people hurry | x0.9 | Pop, Rock |
| Old Quarter Underpass (west, outskirts) | 3 fans | steady local commuters; off peak on Sundays | x1.0 | Folk, Blues |
| University Underpass (east, outskirts) | 8 fans | students: very busy, skint | x0.75 | Pop, Rock |
| Southbank Underpass (south, over the river) | 15 fans | late theatre crowds, open till midnight | x1.05 | Blues, Pop |
| Park Bandstand | 12 fans | quieter, people stroll slowly (walk speed x0.5, the slowest in town: good for drums, as slow people are easier to hit with bombs) | x1.2 | Folk, Blues |
| Riverside | 25 fans | busy-ish, relaxed | x1.5 | Blues, Rock |
| Neon Row (west of the centre) | 20 fans | an alley of bars and clubs: dead early, packed from 9pm; open 6pm-1am every night; £12 an hour | x1.4 | Rock, Pop |
| The Local (pub, south-west by Home) | 25 fans (locked until then, even while other venues are unlocked for testing) | indoors, one small crowded room: packed at lunch (12-2pm) and dinner (5-8pm), even more on Saturdays, quiet otherwise; open 11am-11pm (Saturday till 1am); £10 to play, no permit; unlimited range, x1.8 resistance | x1.4 | Folk, Rock |
| Student Union (on the University campus, north-east) | 15 fans (open now while venues are unlocked for testing) | indoors like The Local, a students' bar with cheap beer (£2 pints): blue walls, gig posters; only 18-25 year olds; packed from 7pm (busiest Wednesday, Friday and Saturday), a lunchtime crowd, quiet otherwise; open noon-midnight (Friday and Saturday till 2am, Sunday till 10pm); £10 to play, no permit; unlimited range, x1.3 resistance | x0.8 (students are skint) | Pop, Rock |
| The Docks (on the Southbank quay, across the river, by the cranes) | 10 fans | a concrete quay: warehouses with roller doors along the top, the harbour with a moored fishing boat along the bottom, crates, barrels and bollards; dead quiet (x0.3) unless a cargo ship is in, then busy (x2): ships come in through the drawbridge when it opens at 9am and 3pm, tie up at 9:20am and 3:20pm, and leave at the next opening (12pm, 6pm); Sunday only the morning ship. The ship shows on the map tied up off the Southbank quay (west of the drawbridge, the east crane over it, mooring lines to the quay) and alongside the quay in the scene, and the venue card and Open now list say whether a ship is in; open 6am-8pm (Sunday 8am-4pm); £8 permit; x1.2 resistance | x1.3 | Folk, Blues |
| The Footbridge (on the old wooden footbridge over the river, west) | 6 fans | a narrow planked deck (about half the usual depth) between wooden railings, with the river above and below it and the far bank beyond; no lower walkway (passers-by all use the deck, and the crowd stays on it); benches and lamps along the top railing; busiest for evening strolls (5-9pm) and at weekends; open 7am-10pm; £7 permit; no path on the map, the pin sits on the bridge | x1.1 | Folk, Pop |
| The Sky Tower (the rooftop bar on the town centre's glass office tower) | 40 fans (always) | indoors like The Local (everyone on the terrace hears you, no permit or police): a roof terrace of warm dark paving with soft pools of light by the bar and stage; the evening sky, stars and a moon behind the town's skyline (lit windows) seen through a dark, see-through glass railing with planters; the lift (way in and out); a bar whose mirror and shelves hang on a slate back wall under a little canopy; warm string lights on a thin wire between slim posts; a slate stage with a blue rug, and the pub's table layout; open 5pm-midnight (till 1am Friday and Saturday), closed Sunday; £20 to play; busiest from 9pm and on Friday and Saturday nights; x1.6 resistance (a smart crowd who've heard it all) | x2.2 (the best) | Blues, Pop |

- There are several **station underpasses** around the town (same rush hours, 7-10am and 4-6pm, x2.2 people vs x0.7 the rest of the day),
  each with its own crowd, hours and permit price (£6-9). **[Prototype]**
- **Each station looks different:** its own wall tiles, stripe and ceiling colours, and its name on the sign
  in the middle of the wall (Central: grey-blue with teal and coral; Old Quarter: cream tiles, green and
  maroon; University: lavender and butter; Southbank: river blue). The tunnels and the network map sit at
  different places along each wall, and the street props are mirrored at some stations. **[Prototype]**
- **Station furniture:** tunnel mouths in the wall, with hanging signs over them ("< PLATFORMS 1-4",
  "WAY OUT ^", "PLATFORMS 5-8 >", or "CAMPUS" / "THEATRES" / "RIVER LINE" at the other stations). Passers-by
  heading indoors can walk off into a tunnel, like shop doors elsewhere. Also: a **network map** on the wall
  (coloured lines, stops and a red "you are here"), where people stop to work out their route; a **ticket
  booth** with a clerk and a TICKETS board, where people stop to buy a ticket; a **signpost** with finger
  signs to the platforms, the tickets and the way out; platform number plates on the pillars; ordinary bins
  and a pair of green and blue **recycling bins**; and a bench at Old Quarter and Southbank. Sign lettering is
  a tiny built-in pixel font drawn in code (no font files). **[Prototype]**
- **Ticket queue:** people who stop at the ticket booth queue up for it, one behind the other (up to 5);
  only the person at the front is served (2-3.5 s), and the queue moves up. A group sends one person to
  queue and the others wait beside them. If the queue is full they walk on, and after 18 s of waiting
  they give up ("I'll pay on the train"). **[Prototype]**
- **Turnstiles:** a row of turnstile gates across the walkway to the right of the pitch (5 lanes between
  barrier cabinets), with an "ENTRANCE > / < EXIT" sign. Everyone goes through the middle of a lane, never a
  cabinet: passers-by, and also listeners, friends, reporters and police on their way to or from the busker. Each person pushing through turns that lane's three-armed turnstile a third of a turn (its
  lights go green while it turns, red when it's still). **[Prototype]**
- **Railing:** from the front turnstile along to the end of the station, a railing ("TICKETS ONLY" signs)
  closes off the walkway beyond the gates, so the platform tunnels (all on that side) can only be reached
  through the turnstiles. Anyone whose way crosses it goes round by the gates, and nobody stands to listen in
  the gates or on the railing. Tunnels before the gates are the way out. Passers-by don't plan stops or doors on
  the far side of the railing from them. **[Prototype]**
- Favoured styles are twice as likely to be the one a passer-by leans towards there.

## Time and the calendar

- An in-game clock tracks the day number, weekday and time. The game starts on Monday, day 1, at 08:30, at home, with £20. **[Prototype]**
  - The clock is an analogue 12-hour face (100 px) in the top-left corner all game long, with an "am"/"pm"
    tab on the bottom of the rim. During a set it follows the set's time and has a bar underneath for how much
    of the set is left. **[Prototype]**
  - A **timeline** along the top (between the name and cash pills, or just under them on a narrow screen) shows
    the next 5 hours split into hours, each marked by a faint vertical line: at 9am it shows 9am, 10am, 11am, 12pm and 1pm. The left edge is now, so
    it only moves when game time moves (during a set, walking, waiting, working or sleeping); midnight shows the
    day's name. Booked time shows as coloured bars, named when there's room: permits in coral (a permit from 10am
    to 1pm fills that stretch) and work shifts in green. **[Prototype]**
  - Times in text use a 12-hour clock: "2:20 pm", and opening hours and permits
    as "9am-5pm" (closing at midnight shows as "midnight"). **[Prototype]**
- Time only moves between gigs: a set takes 1 hour, going anywhere takes as long as the walk along the roads (see Travel below),
  the player can wait an hour, and sleeping lasts until rested (at most 8 hours). There is **no bedtime**: when to sleep is
  always the player's choice, and nothing is locked late at night (wait, rest, head out, lessons). **[Prototype]**
- **Sleepiness (body clock) and grumpiness**: separate from energy, a slow-moving **sleepiness** score (0-100)
  follows a natural sleep-wake (circadian) rhythm. It's made of two parts: **sleep pressure**, which builds
  slowly while awake (1.5 an hour) and drains while asleep (3 an hour), so it reflects how much sleep the hero
  has had over the last few days; and the **body clock**, which adds up to about +14 at night (sleepiest 2-6am,
  with a small dip after lunch) and takes about 10 off in the early evening, when the hero is most alert.
  Sleepiness = 1.5 x (pressure + body clock), from 0 (not tired at all) to 100. **[Prototype]**
  - Above 60, each hour awake risks turning **Grumpy** (up to 30% an hour at 100). Grumpy is a temporary
    debuff: powers -15% (damage, strumming speed, crit chance) until they sleep for an hour or more. **[Prototype]**
  - At 60 or more everything also drops faster until they sleep it off: energy costs (sets, walking, practice, songs,
    shifts) and hunger while awake are **x1.5**, and each hour awake costs 3 happiness and 2 health on top of anything
    else wearing them down. Buttons show the higher costs. Hunger while asleep is unchanged. **[Prototype]**
  - Simulated over a week: sleeping 11pm-7am or midnight-8am never gets grumpy; 1am-8am every night
    (Neon Row) usually does after about 5 days; 2am-8am after about 3; 3am-8am after about 2. **[Prototype]**
  - Shown as "Sleepy" with a little progress bar in the top bar (lavender, coral above 60, with a tick at 60),
    a lavender sleepiness bar on the Home screen with the same mark, a little grey rain cloud over the hero's head while grumpy, and a notice when it starts. **[Prototype]**
  - The game starts with the hero not tired at all (sleepiness 0). On a normal day it rises to about 40 by
    11pm and is back near 0 after a night's sleep. **[Prototype]**
- Time never jumps: waiting, resting, eating, a lesson, a work shift and sleeping all run the clock
  forward over a moment (about 1.5 seconds per game hour, 1 to 5 seconds), with the clock hands and the timeline
  moving along and a small "Resting… 10:40 am" card with a progress bar. Buttons wait until it's done. **[Prototype]**
- **Outdoor and public venues never close:** Market Square, the four underpasses, the Park Bandstand, the Riverside, Neon Row, the Docks and the Footbridge.
  You can play there at any hour. The hours below are their **peak hours**; outside them few people come by: 0.3x an ordinary hour's crowd (no rush
  hours), and 0.12x from midnight to 5am, but never less than 0.1x. **[Prototype]**
- **Indoor venues close:** The Local, the Student Union and the Sky Tower. The hours below are their opening hours; outside them you can't play. **[Prototype]**

| Venue | Mon | Tue | Wed | Thu | Fri | Sat | Sun |
|---|---|---|---|---|---|---|---|
| Market Square | 08-18 | 08-18 | 08-18 | 08-18 | 08-18 | 08-18 | 10-16 |
| Station Underpass | 06-23 | 06-23 | 06-23 | 06-23 | 06-00 | 08-00 | 08-22 |
| Park Bandstand | off peak | 10-20 | 10-20 | 10-20 | 10-20 | 09-21 | 09-21 |
| Riverside | off peak | off peak | 16-23 | 16-23 | 16-00 | 12-00 | 12-22 |
| Neon Row | 18-01 | 18-01 | 18-01 | 18-01 | 18-01 | 18-01 | 18-01 |
| The Local | 11-23 | 11-23 | 11-23 | 11-23 | 11-23 | 11-01 | closed |
| Student Union | 12-24 | 12-24 | 12-24 | 12-24 | 12-02 | 12-02 | closed |
| The Docks | 06-20 | 06-20 | 06-20 | 06-20 | 06-20 | 06-20 | 08-16 |
| The Footbridge | 07-22 | 07-22 | 07-22 | 07-22 | 07-22 | 07-22 | 07-22 |
| The Sky Tower | 17-24 | 17-24 | 17-24 | 17-24 | 17-01 | 17-01 | closed |

- **The Student Union** is the second indoor venue, on the University campus: the same room layout as The Local
  (pay £10 at the bar, the whole room hears you, patrons come and go by the door) but painted its own way (blue
  walls, a grey floor, gig posters, a "£2 PINTS" sign over the bar) and everyone there is 18-25. **[Prototype]**
- **The Local** is the town's pub, and the first **indoor** venue. **[Prototype]**
  - **Paying to play:** an open mic, £10 to play a set, paid at the bar when the set starts (the briefing's
    button says "Pay £10 and play"; it's greyed out without the cash). There's no permit and no police
    indoors, so the Town Hall's permit desk doesn't list it. The last-set card notes the fee under tips.
    Open 11am-11pm every day, and till 1am on Saturday night. Unlike the street venues, it closes:
    outside those hours you can't play (the briefing says "closed" with today's hours, and the
    button reads "Closed"), and the map pin shows "Closed" with the hours.
  - **The whole room hears you:** indoors the range is unlimited, so every patron in the room can be hit and
    the range ring is hidden. To balance it, the regulars are a tough crowd: x1.8 resistance.
  - **The room:** one small room, about a screen across (21 units) and a screen deep, with dark outside it.
    The camera, the busker and anyone coming in stay inside. It has wooden floorboards, side walls, and a deep
    red back wall over dark panelling under a beamed ceiling with hanging lamps. Along the back wall are the
    front door ("WAY IN & OUT"), a fireplace with a clock, a window that shows the sky outside, pictures, an
    "OPEN MIC / £10 TO PLAY" chalkboard behind the stage, and a bar along the right (taps, bottles, a mirror and
    a barmaid) with a dartboard at its end. The busker plays on a low wooden stage with a rug, mic stand and amp.
    It's packed in: nine round tables with three stools each and five spots where friends stand chatting. No
    dogs indoors. The light is always warm lamplight.
  - **Patrons:** when the set starts, the regulars are already in, and how many depends on the time.
    - **Busy times:** lunch (12-2pm, crowd x1.8) and dinner (5-8pm, x2.2) are packed, Saturdays x1.4 on top.
      Then almost every table and standing spot is full (two or three at each) and the bar has two or three
      people at it. The rest of the time it's quiet (x0.7): about half the places are taken, some by one person.
    - **Coming and going:** the regulars stay 10-60 s before moving on. Newcomers come in through the door in
      groups of 1-3, more often at busy times. Each group makes one or two stops, picking somewhere nearby
      with room for them all: the bar (3-5 s, "Pint, please!", never twice running), a table (15-35 s, sat
      down) or a standing group (12-28 s). If there's no room anywhere, they turn round and leave. When they're
      done they leave by the door.
    - **Having fun:** at tables and standing about they hold a pint (or a glass of red), and now and then they
      laugh or say "Cheers!". They can be played to anywhere, and once won over they come to the stage like
      anyone else (tip and listen).
    - **Nobody walks out on you:** when a won-over patron is done listening (or gets bored), they don't leave.
      They go straight to the bar to spend some money ("Round on me!"), then stay for the rest of the set,
      going between the bar, tables and standing groups, and can't be hit again. Friends who were tagging
      along go back to their evening as normal patrons (still to be won over).
- **Neon Row** is the night-time spot: open past midnight, until 1am. Hours past midnight belong to the night
  before (so Monday's 18-01 runs into early Tuesday). Its permits can run past midnight (e.g. 11pm-1am, or
  12am-1am bought as part of Monday night), and the alley has neon signs, glowing doorways, puddles and a
  velvet rope outside the club. The set is played in the alley too: the bars face it along the top under strings of
  bulbs, and the roofs of the buildings on the near side close it in along the bottom, so there's no lower walkway:
  everyone comes along the alley, as on the Footbridge. **[Prototype]**

- Busy times: the Underpass at rush hour (07-10, 16-18), the Market from 11am to 3pm (x1.8, x0.85 otherwise), the Park in the
  afternoon, the Riverside late evening. **[Prototype]**
- From 18:00 venues switch to the dusk look. **[Prototype]** (This replaces alternating midday/evening permits.)
- The town map has a Calendar view showing the week ahead's opening hours (peak hours for the outdoor venues), starting from today,
  with your permits marked in coral, a row for the Town Hall's hours and a row for your work shifts. An "Only permits and jobs" button
  filters it down to just the venues you hold a permit for this week and your shifts ("Show everything" switches back). **[Prototype]**
- Rival buskers' bookings, fully booked slots. **[Later]**
- More venues, venue reputation, and venue-specific events. **[Later]**
- Equipment: better guitars, amps, a mic, a hat for tips. **[Later]**
- Progress is saved between sessions. **[Later; prototype keeps progress until Play mode stops]**

## Management layer

- **Permits** are bought at the **Town Hall**, a pin on the town map (a columned hall with a clock tower and flag, on a lavender square) with its own opening hours. **[Prototype]**

| Town Hall | Mon-Fri | Sat | Sun |
|---|---|---|---|
| Opening hours | 09-17 | 10-13 | closed |

  - The permit desk: pick a venue, a day (today plus up to 6 days ahead), a length and a start time.
    Lengths are **1 hour, 2 hours, 4 hours or the day's peak hours**. Outdoor venues never close, so a permit can start at any hour
    (off-peak hours are paler) and run on past midnight. Off-peak permits cost the same.
    You can hold several permits, but not two that overlap at the same venue. **[Prototype]**
  - Base price per hour: Market Square £5, Station Underpass £8, Park Bandstand £10, Riverside £15.
    Longer permits are cheaper per hour: 2 hours costs 1.8x, 4 hours 3.2x, and the peak hours 0.7x per hour.
    The peak hours run from their start (or the next whole hour, if bought today) to their end, and need at least 2 hours. **[Prototype]**
  - Each set takes one in-game hour. With a longer permit you can leave (go home, eat, rest) and come back
    to play any time during the window: the venue's pin keeps showing the permit. If less than an hour is
    left, the set is cut short to fit (at least 15 minutes left to start one); after that the permit is thrown away. **[Prototype]**
  - Arrive early and starting the set waits until the permit's start time. Waiting counts as resting: energy comes
    back at the resting rate for where you are (+20 an hour away from home), shown on the button ("resting +N energy"),
    and time passes visibly. So waiting can get a too-tired busker back on their feet. Arriving early for a job
    shift rests you the same way. **[Prototype]**
  - A set is one hour. **[Prototype: a 60-second set shown as one in-game hour]**
  - Time of day matters: rush hour is busy but people hurry; evenings are slower but more generous. **[Later]**
  - The council limits how many buskers each area allows; areas can be fully booked. **[Later]**
- **Rival buskers** (AI) also get permits and play nearby, competing for the same passers-by in a
  tug-of-war. **[Later]**
- Calendar / weekly planner for permits, in the spirit of a Football Manager fixture list. **[Prototype: Calendar view on the map]**

## Travel

- The town's roads are a graph: every road is a straight line, junctions are where roads cross, and each
  place (venues, Home, Town Hall, Job Centre, workplaces) joins the lane at its door, or its nearest road by a short lane (drawn on the map). **[Prototype]**
- Travel takes the shortest route along roads and paths. Time = route length x 45 minutes per map-width
  (the town centre is about one map wide), rounded to 5 minutes, at least 5. E.g. Home to Central Station
  Underpass 15 min, Home to Market Square 25 min, Home to Old Quarter Underpass 60 min. **[Prototype]**
- The hero walks along the route on the map (longer walks take longer to watch); hovering a place shows the
  route as a dotted line, and pins show how many minutes away they are. **[Prototype]**
- **Arriving stops you outside.** Walking or riding somewhere leaves the hero standing at that place on the
  map; nothing opens by itself. A coral **"Visit <place>"** button appears at the bottom centre of the map
  (clear of the pins' labels, the Open now list and the drag hint) and stays while you're there, including
  after you come back out to the map; it goes once you travel elsewhere. Clicking it, or the pin of the place
  you're already at, goes in: a venue's briefing (with the usual no-permit warning before a set), the Town
  Hall, Job Centre, music store, home or your workplace. Closed buildings show "Town Hall: closed" (greyed,
  can't be clicked), a locked venue says how many fans it needs, a pitch outside its peak hours says
  "(off peak)", and an indoor venue outside its hours says "(closed now)" but can still be looked round. **[Prototype]**
- Walking costs energy (15 per hour of walking) and extra hunger (4 per hour, on top of the usual 4 per hour
  as time passes). E.g. Home to the Job Centre and back (70 min) uses about 18 energy and 9 food. **[Prototype]**
- The cost is shown before you go: hovering a place shows a card on the route with the walk time, arrival
  time, energy and food it will cost. Town Hall, Job Centre, Home and permit venue pins show minutes away,
  and the corner clock's hands move on as the hero walks. **[Prototype]**
- **Trains**: the station underpasses are joined by a railway, a separate network from the roads (its
  dotted track shows only while a train is being chosen or ridden): Central to Old Quarter, Central to University, Central to Southbank, University to Southbank. **[Prototype]**
  - Train time = 5 min wait + track length x 12 min per map-width (walking is 45). Fare £2 + £1 per stop. **[Prototype]**
  - A journey can walk to a station, ride, and walk on from the station at the other end. Only the walking
    legs cost energy and extra food; the ride just takes time. **[Prototype]**
  - **Tooltips:** resting the mouse for 1 second on any place on the map (venues, Home, the Town Hall, the Job Centre, the
    music store and workplaces) or on a row of the Open now list shows one small box beside it. It gives the name, when it's
    open or at its peak (or your next shift), and the walk. Venues add what they cost or why they're locked, any
    permit you hold, the crowd and tips, your fans there and the styles they like; the Docks add the next ship. On the hero it also says a click opens
    their profile. The box goes under the icon if there's room, else over it or beside it, never off the screen, over the
    icon or over the panels. The tray's icons use the same 1 second. A venue's longer description is on its own screen. **[Prototype]**
  - **Left click** a place on the map: you just walk there. **Right click** it: a popup asks "Walk or take the train?" with two simple
    side-by-side buttons, each a picture (someone walking, or the stations' head-on train) with the time and cost: "50 min / free" and "31 min / £3" (greyed out without the fare, or "no train this way" when no train saves at least 5 minutes). Hovering a place just draws the dotted
    route straight away (its tooltip says how long the walk is). Map popups
    (this one) sit above the place if there's room, else below, and are kept inside the
    map's edges. No tooltip shows while the walk-or-train choice is up. E.g. Home to the Town Hall: walk 50 min free, or train 31 min for £3. **[Prototype]**
  - **Town layout built around the stations** (so the train is worth taking): each district has its station
    with its places clustered nearby. **Home** is in Southbank, across the river (15 min walk to the Southbank
    Underpass; the Ferry Inn is nearby too). **Central** (by Central Station): Town Hall, Job Centre, Corner Café,
    Sorting Office. **Old Quarter** (by the Old Quarter Underpass): Riff Raff Music and the Supermarket.
    **University** (by the University Underpass): the University Library. The Harbour Docks has moved to Southbank, by the quay. Market Square, the
    Park, Riverside and Neon Row stay in the town centre, within walking distance. From home, the train is
    offered to every district: Town Hall 50 min walk vs 31 by train, Music store 60 vs 43, University Library
    70 vs 35. Across all pairs of places, the train is offered for 152 of 306 (was 56). **[Prototype]**
  - The map opens centred on wherever the hero is (Home is now off the town centre's first view). **[Prototype]**
  - On the map a **train** is animated: while the hero waits on the platform it pulls in along the track and
    slows to a stop, then an engine (coral, with a windscreen and a headlamp) and three teal carriages (flat-drawn bodies with a roof stripe, windows, wheels and couplings) run along the
    track with the hero riding on top, bending round at the stations. **[Prototype]**
  - **Travel animation speed:** about a second per 10 minutes walked, with train time shown three times slower
    so the ride is easy to follow (2-8 seconds a journey; it was 0.8-3). E.g. Home to the Town Hall by train
    takes about 6 seconds, nearly 4 of them on the train. The clock still moves on with the journey. **[Prototype]**
- Bikes and bus passes. **[Later]**

## UI readability

- Only buttons react to the mouse (their fill lightens on hover). Labels, cards, speech bubbles and other
  text never change colour on hover or click. **[Prototype]**
- All UI text is at least 4.5:1 contrast against its background (WCAG AA): dark text on the light panels,
  a darker coral for titles, a dark red for warnings, button fills lightened if needed (e.g. Rock and
  Blues), and speech-bubble text darkened as needed. Floating numbers get a full dark outline. **[Prototype]**

## Prototype scope summary

In: static busker, passers-by spawning and walking past, genre select (pick a starting style, learn the rest via lessons), auto attacks,
critical hits, tips, fans, speech bubbles, crowd slowing, bored listeners walking off, one timed set
as the permit slot, end-of-set summary on the map, Town Hall permits, venues with opening hours, a clock and calendar, 4 upgrades including one area skill. Flat pastel shapes generated in code (day and dusk) and
IMGUI UI; code-generated guitar music; no art, recorded audio or save data.

Out (later): rival buskers, shared fans, fully booked slots, equipment, more skills, vocals and sound effects, art, saving.

## Open questions

- Should the genre switch have a cooldown or cost, so it's a decision rather than spam?
- Should passers-by give hints about their taste (clothing, walk speed, a thought bubble)?
- Is a fan only made by a critical hit, or also by a run of matching-genre hits?
- How do rival buskers "steal" a passer-by mid-way: shared resistance bar, or separate ones?



## Nobody gets stuck on props

People steer round props (see Obstacles). Three things make sure nobody is ever trapped:
- Wedged between two props (sliding along one walks into the other), they step straight out, along both props' outward directions added together.
- Spots in the busker's crowd are moved off props and out of gaps between them.
- A safety net: anyone who has tried to walk for 1.5 seconds and got less than a quarter of a unit slips past the props for 1.2 seconds.

## People strolling on the map

Just for show: 18 little people (6 late at night, 11pm-6am) stroll slowly along the paving either side of each street (just outside the kerb, off the tarmac; streets that cross the river stop at its banks), the riverside promenades and the footbridge, stopping now and then and turning back at the end of a street. They stay off the harbour drawbridge (the east ring road's walk stops either side of it). They are drawn under the buildings and pins, so a roof or pin in front hides them, and they take no clicks, so pins, dragging and labels work as before. Same outlined, shaded style as the buildings, about 22 px tall.

**Drawing order.** The districts are drawn in two passes: first their ground (paving), then the street walkers, then the buildings, trees and stalls. A building in front of someone hides them, and someone in front of a building shows. Walkers on the promenades and the footbridge are drawn over those walkways. Place buildings (venues, workplaces, home) are drawn after the walkers too, and pins on top of everything.

**Map polish.** **[Prototype]**
- Street walkers are drawn in depth order: anyone whose feet are below a building's base is drawn in front of it; only someone whose feet are on a plot, or above a tree's foot behind its crown, is hidden by it. Walkers on the far side of a street stand 10 px further down (not 14), just clear of the plots.
- Building walls start a roof-corner's radius (6 px) in from the roof's rounded corners, so no square corner pokes out past the roof as a dark spike. Old Quarter walls (timber, brick, stone) have an even 1.5 px outline all round both walls (the steep side wall's outline no longer overshoots), and anything upright on the front wall (timber posts, windows) is slanted with it as one smooth shape. Windows (old and modern) are spread evenly along the wall with equal margins at both ends. Timber posts stand at both ends of the wall and midway between each pair of windows, from the top beam to the bottom beam.
- Paths that meet a promenade stop exactly at its paving. The bandstand's gravel path curves out to one side and back, then its last 22 px ease across to finish centred on a stone threshold on the paving's edge, flaring a little evenly on both sides with its grassy edge alongside; no lamp, bench or tree stands where any path comes onto a promenade.
- **Southbank's waterfront** (east of the old bridge to the map's edge, broken by the east ring's drawbridge) is a working harbour instead of the promenade: a concrete quay with slab joints, a dark edge, a yellow safety line and timber fenders over the water, bollards every 60 px, a few stacks of shipping containers, two yellow dockside cranes (a portal of legs, a lattice tower, a cab, a jib out over the water with a hook gently swinging), and a barge tied up in the river by two lines. No lamps, benches or trees there. The south bank's walkers still walk along it. The promenade carries on west of the old bridge as before.
- **No boxed-in buildings:** a block three or more rows deep has a paved lane (20 px, lighter paving with an edge either side and joints) across it below every second row, so every middle row fronts onto a lane that runs out to the roads at either end; a wide block's split down the middle is a matching lane (was a 12 px alley) from the road above to the road below. The extra room means some shallow blocks now fit two rows instead of three, so their middle building is gone. **[Prototype]**
- **A plain grid of lanes:** a block's lanes run straight through from road to road, meeting at crossroads. In the blocks with places in them, a lane passes each front door (`TownLanes.Blocks`, `lanes` and `middle`), so nothing needs a path of its own beside a lane. In the town centre the lanes cross in the market square. All the paths are one width and style, except the park's gravel, the alley and the footbridge.
- **The lanes are for walking:** the hero's routes use every lane between the buildings as well as the roads, and turn off a place's own path wherever it crosses one, so many walks are shorter (Town Hall to the Sky Tower 15 minutes instead of 30, Neon Row to the Footbridge 10 instead of 30). Each lane is paved right out to the road, promenade or lane it leads to; one that runs into a place's own building or the churchyard stops there. Paths fill in the gaps: down the grass between the Old Quarter and the town centre and beside the University, from Neon Row's alley to the promenade, into Market Square between the top stalls and from the east, round the Corner Café and the Town Hall, and from a front door to a lane just below it. A few of the people strolling about use the lanes too. Cars keep to the roads. The map draws the lanes and the routes follow them from the same sums (TownLanes). **[Prototype]**
- **Stepped buildings:** a full-height lower block (rows of windows and a door in the middle of its front), its flat roof a terrace with a parapet, and an upper storey set back so that all of it (roof and walls) sits inside the lower roof with an even margin. Both flat-roofed with the same lean; only the upper roof has skylights and plant, so nothing is half covered. Too shallow for that and it's a plain block. The round tower beside a wing always stands on the wing's left, so its lean never hides the wing's roof. **[Prototype]**
- **Two tall buildings** in the town centre, two to three times their neighbours' height (64 px): a blue-glass office tower (seven rows of windows) and a slim stepped tower on a low podium with a door, a crown storey set back on top. Each stands in the second row of its block, so its height rises over the row behind, not a road, lane or pin. **[Prototype]**
- The Sorting Office moved to x 1.06 so its building sits wholly on the campus brick, clear of the green strip (it straddled it); the University label moved right to clear its pin. Every other place building sits inside one block. **[Prototype]**
- **Paths lead to the front door:** a place building's path leaves from its door (below the pin): straight down to a road below, along its front to a road at the side, or, when the road is behind it (the Sorting Office, The Local), along the front and round its right-hand side up to that road. The walking routes follow the same way (pin, door, corner, road), adding a few minutes to those two. Neon Row's way is straight up its alley to the high street. **[Prototype]**
- **Profile damage for drummers:** the Powers by style table shows a drummer's real bomb damage, worked out the same way the set does (the hit times the blast's 86% in the middle and 38% at its edge): "6.9  edge 3.0" at Lv 1, under "Bomb damage" and "Hits / sec", with a note that a bomb hits everyone in its blast. The guitar row is unchanged (8.0 per note), and the walking penalty is only mentioned for the guitarist. **[Prototype]**
- **The Sky Tower** on the map: the blue-glass office tower (84 px tall, four times its neighbours) is now the venue's own building, at (0.62, -0.06), clear of the Town Hall below. Its pin sits on the tower's face under the roof, with a door at the foot of its front wall; its path runs from the door along the front and round the right-hand side up to the north ring (70 min from home). Its map icon is a little glass tower with lit windows. The ground cleared round it is a little plaza: trees in round planters with a bench beside each, wherever the ground is free (off buildings, paths, roads and other places). It has map arrivals when busy and shows in the calendar and the Open now list like every venue. The other tall building (the slim stepped tower) stays in its block. **[Prototype]**
- **The church in the town's style:** the church is no longer a detailed picture: it's built from the same rounded blocks as the other buildings (outlined walls in the 3/4 view, rows of windows that light up at night, a soft shadow). Just two blocks of the same depth on one front line, so they join cleanly: a long nave under a pale slate pitched roof, and a taller square west tower in pale stone. The nave has one row of tall windows, centred along its front and slanting with the wall (they light up at night too). The tower's front is plain, with a clock, a narrow arched window and an arched door on one centre line that leans with the wall (the door and window sides slant with it too), and its roof is a slate pyramid seen from above like the town's other roofs, with a gold cross standing up from the point. (Core/ChurchPicture.cs is no longer drawn.) **[Prototype]**
- **Churchyard wall and tree:** the Old Quarter church's yard has a low drystone wall instead of a hedge, in the map's 3/4 view: pale coping, stone joints, its front face showing along the near side, and a gap for the gate on the town side between two square posts, where the path comes in. The wall is a darker grey than the paving round it, with a dark outline, the east side's outer face showing and a shadow beside it, so it stands out on the cobbles. The dark pine squeezed into the top corner by the spire is gone. A broad leafy tree now stands in the bottom-left corner, with the graves leaving room round it, and the yew beside the church stays. **[Prototype]**
- **A wider river:** the river on the town map is drawn 48 px (6% of the town's height) wider than before, room for two boats side by side. The map keeps its fractions: heights go through one stretch (BuskingHUD.RY) that leaves everything north of the river alone, widens the open water between the embankments (0.90 to 0.96) and moves everything south of it down, so the bridges get longer and Southbank, its venues, paths, walkers and cars all move together. The moored barge and the cargo ship are kept close to the Southbank quay. Travel times are unchanged. **[Prototype]**
- **The wharf meets the promenade:** the Harbour wharf's deck now comes down to the north promenade at the same level instead of running over it and stopping at the water. The promenade's paving, kerb, embankment wall and railing carry on under the wharf's foot to its far side, a timber sill marks where deck meets stone, and the embankment turns the corner into the harbour. (The landing is drawn with the promenades, after the river: drawn with the quay, the river painted over its wall.) **[Prototype]**
- **The map at night:** from 6pm to 6am, the same hours the outdoor scenes switch to their evening light, the town map goes dark under a dusky blue-purple shade and most building windows glow warm yellow. Pins, the hero, cards and route lines are drawn over the dark, so they stay bright. **[Prototype]**
- **Tips cut, and higher-level people tip more:** someone won over tips 30% of the time at level 1, 5% more each level up to 80% (their favourite style adds 20%, a crit always tips); it was a flat 70% (90% for their favourite). A tip is £1 at level 1 and grows 30% a level (about £3 at level 10, £5 at level 20), where it was £1-2 growing 15% a level. The extra £1 a happy listener may drop on the way out is now 8% (was 15%). Average tip per person won over, old to new: level 1 £0.70 to £0.30, level 5 £1.40 to £0.90, level 10 £2.00 to £2.20, level 20 £3.30 to £4.30 (before favourite style, crits and the venue's multiplier). **[Prototype]**
- **Surnames:** everyone in town has a first name and a surname ("Priya Okafor", "Tom Kowalski"), from a mixed list of 50 you'd hear in a British town. They show wherever names do: the fans list, the reporter in the paper. Fans saved before this keep their first name only. **[Prototype]**
- **Damage cut by a quarter:** the base hit is now 6 (was 8) for both instruments, so guitar notes do 6.0 and a drum bomb 5.2 in the middle (2.3 at the edge) at level 1, and their balance is unchanged. An average passer-by who doesn't mind your style now takes about 6 notes (was 5). **[Prototype]**
- **Angry faces:** once someone is hit during a set with a style they dislike, they look angry (only while that style keeps playing): the face goes red, the brows come down into a frown, and puffs of steam rise from both sides of the head. People who are won over smile. The face is part of each person's drawing (eyes, brows, mouth and steam hang off the body with the head), for every look, police included. Auto-aim skips angry people while anyone else is in range (click one to play at them anyway). Eyes have little whites so they show on every skin tone. An angry person can still be won over, but grudgingly ("Hmph. Not bad, I suppose."): they never tip or become a fan, even on a crit, and keep a plain face. Switch style and they calm down. About a quarter of people dislike any one style (25% each at Market Square; elsewhere 22% for a venue's two favoured styles, 28% for the others). **[Prototype]**
- **Winning the police over:** an officer on patrol can be played at. Auto-aim leaves them alone, so click them, though drum blasts still catch them. They're 2.5 times as tough as an average person at that venue (a person of the venue's level, times its toughness), with a resistance bar, a level and their own opinion of each style like anyone. Win them before they give their verdict at the permit check and they enjoyed it too much to care: "Lovely tune, carry on!", a little dance, and no fine (and no end to the set for an overdue fine) for the rest of that set. Too late, and the check goes ahead as before. They never tip or become fans. **[Prototype]**
- **Guitar notes in time:** while the backing is playing, a guitarist's notes land on the music's sixteenths (each eighth step of the backing, or halfway through it), so the wait for a note is at most about 0.13 s (0.17 s in Blues). Like the drums, the timer banks its speed, so the average rate is still the profile's notes a second. A note on an eighth step moves to the nearest note of the chord playing; one between steps is a softer passing note from the scale. Drummers now also hit the "and"s whenever their sticks are faster than the beat (it used to need three-quarters of a beat), so every level's speed gives more hits in every style. **[Prototype]**
- **Damage numbers to one decimal place:** the number that pops up over someone you hit (guitar notes, drum bombs and crits) shows one decimal place (5.6, 6.2, CRIT 14.0), so a style level's bonus is visible. The maths was never rounded: hits and resistance are exact. **[Prototype]**
- **The Docks on Southbank:** The Docks venue's pin is on the Southbank quay at (1.0, 0.997), on the south promenade's line so its path is the quay itself; the Harbour Docks (dock worker job; pay, days and hours unchanged) is just behind it on Southbank at (1.12, 1.065), its door on the south ring. The cargo ship ties up off the quay at x 1.1, clear of the drawbridge, on the same timetable. Walking from home: The Docks 35 min (was 45), Harbour Docks 40 min (was 55). **[Prototype]**
- The old timber quay down the harbour's west side is quiet scenery now (The Docks venue and the Harbour Docks moved to the Southbank quay; the boats stay moored in the harbour). It is a deck of long timber boards (a joint only every fifth board, a fleck of grain here and there) in the buildings' three-quarter view: its side and end showing (outlined), piles in the water with a shadow, a timber edge, bollards, a ladder down, and crates and barrels here and there. It runs from the high street's pavement to the promenade's end.
- Place buildings stand at least 17 px clear of any road (the verge and a strip of pavement, like the ordinary buildings), measured from their front wall's base. Home and the Ferry Inn moved up to y 1.065 so their buildings and pins clear the road without being nudged. A place whose nearest road is behind it but has one within 0.12 below goes down to that one (to its front door), so Home and the Ferry Inn still join the south ring.

**Busy venues.** While a venue is open and busier than normal (crowd x busy factor over about 1), a little crowd comes to it on the map: 1-2 when it's a bit busy, up to 5 at its busiest, and 20 at most across the map. Nobody comes to a venue that's closed, off peak or at normal or quiet times, so the Docks only has a crowd while a ship is in. Everyone **arrives**: each fades in at a random point all round the venue (70-150 px off, near or far, in any direction) and walks up. At an outdoor venue they head for their own spot of open ground anywhere within a circle round the pin (44-115 px out), stand about a while shifting from foot to foot, then fade away so the next can come; at a building (The Local, the Student Union, Neon Row's club) they walk to the door and fade out going in. Every spot is checked: never on tarmac, in the river or harbour (the footbridge deck is fine), on a building, garden or car park, under the pin, or on top of someone else, and the way in is clear of buildings and water (crossing a road is fine). On the footbridge and the quay that leaves the deck, the walkway and the banks, so they spread along them. Each person has their own timing (about 15 s a visit), so they don't move as a group. Drawn under the pins; they take no clicks.

## Building walls on the map

Each building's front and right-hand walls are single parallelograms, drawn as one rectangle under a shear (GUI.matrix), with a slightly bigger dark one behind for the outline. (They used to be a rectangle with a triangle at each end, which showed seams and a stray vertical line at the corner in Unity.)

## Map controls

Under the top bar, a small tray with three icon buttons (no words): Calendar (a wall calendar; it turns butter and says "Back to the map" while the calendar is open), Go home (a little house) and Rest here for an hour (a crescent moon and a "z"). Each shows its name after a second on hover, the rest one with the energy you'd get back. Beside the tray, only when it matters, a short warning: a fine to pay at the Town Hall, that food is low, or that you're too starving, ill or tired to play. The date is in the top bar, and the no-permit fine is on the set briefing when you're about to play without a permit.

## Money

The town is British: money shows as pounds (£) everywhere (amounts unchanged), including the Student Union's "£2 PINTS" sign and "£10 TO PLAY" board (the pixel font has a £). Cars drive on the left.

## Cars on the map

Just for show: 14 vehicles by day (4 late at night), of every kind, drive round the town's roads (the streets and ring roads, not the footbridge or the promenades), in the left-hand lane (DriveOnLeft in BuskingHUD switches it), turned to face the way they're going. At each junction a car turns at random or carries on, never straight back unless it's a dead end. Roads that reach the edge of the map run straight on past it (square to the edge, kerbs and dashes carrying on; the river too), and a car that reaches the edge drives off it; a new one of a random kind and colour comes in along another edge road out of sight, so the count stays the same. Each turn is a smooth curve (a cubic Bézier) from its lane on one road into its lane on the next, starting and ending 22 px either side of the junction; the car faces along the curve and eases down to about half speed for it, then back up. At a dead end in town it swings round in a wider U-turn into the other lane. Before turning it waits for room on the road it's turning into. They keep a gap behind the vehicle in front (more for a bus or lorry) and give way at junctions to anyone already crossing or turning, so they never drive through each other, and they wait short of the harbour drawbridge while it's up (one on it as it opens has just got across). They don't use the rings' short stubs below the south ring. Drawn on the roads under everything else, and take no clicks.

**Stations.** At a busy station underpass, half arrive the same way (fade in somewhere round it, walk to the entrance under the pin and fade out going in) and half do the opposite: fade in at the entrance and walk off to a spot of their own, fading out there. Same numbers and cap as the other venues.

**Calendar rows.** Each row is labelled by a small copy of the place's map pin (its colour and icon) instead of a name: the venues, the Town Hall (its picture) and your shifts (the Job Centre's briefcase). The four underpasses share the train icon, so each has a little dark tag with its initial (C, O, U, S). Hovering an icon shows the full name and a second line (today's hours, "where you buy permits", or "no job yet"). The day columns take the freed width.
