# MidiPlayer

> **Your own songs, with the sound of a sound font, in your hand.**

A player of MIDI files for an Android phone. It takes any SF2 sound font, and
while the song goes on you can mute a track or give it another voice.

| Play | Mute | Voice | Songs |
| --- | --- | --- | --- |
| ![A song goes on: each of the 16 tracks has a voice, a meter and a mute key](docs/pictures/play.png) | ![Some tracks are on mute, and the low track has another voice](docs/pictures/mute.png) | ![The voices of one family, to be touched](docs/pictures/voice.png) | ![The list of songs](docs/pictures/songs.png) |

These are pictures of a real phone. The songs in them are the five of
[`samples`](samples), which were made for this page by code in this repository.

---

## In half a minute

1. **What it is.** A player for a phone. All 16 tracks of a song are on one
   screen, each with its name, its voice, a meter and a mute key.
2. **What it reads.** MIDI files (`.mid`, `.midi`) and SF2 sound fonts.
3. **What you can do while it plays.** Mute a track with one touch, or two
   tracks with two fingers. Give a track another voice of the sound font.
4. **What makes the sound.** [`FluidSynth`](https://www.fluidsynth.org/), a sound
   library in C. The app is C#.
5. **What is true today.** It plays on a real phone. The numbers are in
   "Where it stands today".

---

## Where it sits

```mermaid
%%{init: {'theme': 'base', 'themeVariables': {'primaryColor': '#EEF0F4', 'primaryBorderColor': '#343A4A', 'primaryTextColor': '#343A4A', 'lineColor': '#343A4A', 'secondaryColor': '#FFE0C2', 'tertiaryColor': '#FBD0D5'}}}%%
flowchart TB
    classDef normal fill:#EEF0F4,stroke:#343A4A,color:#343A4A
    classDef here fill:#FFE0C2,stroke:#F7893B,color:#343A4A

    SONG["a song<br/>MIDI file"]:::normal
    FONT["a sound font<br/>SF2 file"]:::normal
    PLAYER["MidiPlayer<br/>mute, voice, meters"]:::here
    FLUID["FluidSynth<br/>makes the sound"]:::normal
    OUT["the speaker of the phone"]:::normal
    
    SONG --> PLAYER
    FONT --> PLAYER
    PLAYER -->|each event of the song| FLUID
    FLUID --> OUT
```

---

## How a song becomes sound

`FluidSynth` keeps the time of the song, and gives each event to the player before
it plays it. That is the one place where a mute and a voice come in.

```mermaid
%%{init: {'theme': 'base', 'themeVariables': {'primaryColor': '#EEF0F4', 'primaryBorderColor': '#343A4A', 'primaryTextColor': '#343A4A', 'lineColor': '#343A4A', 'secondaryColor': '#FFE0C2', 'tertiaryColor': '#FBD0D5'}}}%%
sequenceDiagram
    participant F as your finger
    participant S as the screen
    participant P as the player
    participant L as FluidSynth
    
    F->>S: PLAY
    S->>P: this song
    P->>L: the song and the sound font
    loop each event of the song
        L->>P: a note, a voice, or a value
        P->>P: is the track on mute? has it a voice of yours?
        P->>L: what is to be played
    end
    loop 20 times in a second
        S->>P: how hard was each track hit?
        P-->>S: the levels of the 16 meters
    end
```

The screen asks for what it shows. Nothing is sent to it from the thread of the
sound, so a slow screen never holds the sound back.

---

## Mute

A mute is heard at once, and with no click: the level goes down in small steps.
When you take it away, the track comes back with its next note.

```mermaid
%%{init: {'theme': 'base', 'themeVariables': {'primaryColor': '#EEF0F4', 'primaryBorderColor': '#343A4A', 'primaryTextColor': '#343A4A', 'lineColor': '#343A4A', 'secondaryColor': '#FFE0C2', 'tertiaryColor': '#FBD0D5'}}}%%
flowchart TB
    classDef normal fill:#EEF0F4,stroke:#343A4A,color:#343A4A
    classDef here fill:#FFE0C2,stroke:#F7893B,color:#343A4A
    classDef yes fill:#CFF0D6,stroke:#343A4A,color:#343A4A
    classDef no fill:#FBD0D5,stroke:#DD4656,color:#343A4A

    NOTE["a note of the song"]:::normal
    ASK{"is its track<br/>on mute?"}:::here
    SKIP["it is left out"]:::no
    VOICE{"has the track<br/>a voice of yours?"}:::here
    OWN["your voice<br/>goes on the track"]:::yes
    SONG["the voice of the song<br/>stays on the track"]:::normal
    PLAY["the note is played"]:::yes
    
    NOTE --> ASK
    ASK -->|yes| SKIP
    ASK -->|no| VOICE
    VOICE -->|yes| OWN
    VOICE -->|no| SONG
    OWN --> PLAY
    SONG --> PLAY
```

---

## Another voice

A song may say a new voice for a track at any time. Your voice stays all the
same, and what the song said is kept, so that `RESET` can go back to it.

```mermaid
%%{init: {'theme': 'base', 'themeVariables': {'primaryColor': '#EEF0F4', 'primaryBorderColor': '#343A4A', 'primaryTextColor': '#343A4A', 'lineColor': '#343A4A', 'secondaryColor': '#FFE0C2', 'tertiaryColor': '#FBD0D5'}}}%%
flowchart TB
    classDef normal fill:#EEF0F4,stroke:#343A4A,color:#343A4A
    classDef here fill:#FFE0C2,stroke:#F7893B,color:#343A4A
    classDef yes fill:#CFF0D6,stroke:#343A4A,color:#343A4A

    SONG["the track plays with<br/>the voice of the song"]:::normal
    YOURS["the track plays with<br/>your voice"]:::here
    SAYS["the song says<br/>another voice"]:::normal
    KEEP["it is kept,<br/>and not heard"]:::yes
    
    SONG -->|you touch a voice| YOURS
    YOURS --> SAYS
    SAYS --> KEEP
    KEEP --> YOURS
    YOURS -->|RESET, or the next song| SONG
```

---

## The screen, page by page

```mermaid
%%{init: {'theme': 'base', 'themeVariables': {'primaryColor': '#EEF0F4', 'primaryBorderColor': '#343A4A', 'primaryTextColor': '#343A4A', 'lineColor': '#343A4A', 'secondaryColor': '#FFE0C2', 'tertiaryColor': '#FBD0D5'}}}%%
flowchart TB
    classDef normal fill:#EEF0F4,stroke:#343A4A,color:#343A4A
    classDef here fill:#FFE0C2,stroke:#F7893B,color:#343A4A

    TRACKS["the 16 tracks"]:::here
    VOICES["the voices<br/>of one track"]:::normal
    SONGS["the list<br/>of songs"]:::normal
    FONTS["the list<br/>of sound fonts"]:::normal
    
    TRACKS -->|the voice of a track| VOICES
    TRACKS -->|SONGS| SONGS
    TRACKS -->|SOUND| FONTS
    VOICES -->|CLOSE| BACK["back to the 16 tracks"]:::here
    SONGS -->|touch a song: it plays| BACK
    FONTS -->|touch a sound font| BACK
```

| No. | On the screen | What it says or does |
| --- | --- | --- |
| 1 | The orange display | The song, the time, how many tracks are on mute, how many have your own voice |
| 2 | A voice in orange | You gave it, and the song did not |
| 3 | A red `MUTE` | The track is on mute |
| 4 | A green meter | How hard the notes of the track are hit. It is not the measured level of the sound |
| 5 | A name that is too long | It goes left one time, stops at its head, and is then cut with `…` |
| 6 | `RESET` | All goes back to what the song says |

---

## No new memory while it plays

A phone that stops to clean its memory can break the sound. So, while a song
plays and no key is touched, the C# code takes no new memory: **0 bytes**,
and a test holds it there.

```mermaid
%%{init: {'theme': 'base', 'themeVariables': {'primaryColor': '#EEF0F4', 'primaryBorderColor': '#343A4A', 'primaryTextColor': '#343A4A', 'lineColor': '#343A4A', 'secondaryColor': '#FFE0C2', 'tertiaryColor': '#FBD0D5'}}}%%
flowchart TB
    classDef normal fill:#EEF0F4,stroke:#343A4A,color:#343A4A
    classDef here fill:#FFE0C2,stroke:#F7893B,color:#343A4A
    classDef yes fill:#CFF0D6,stroke:#343A4A,color:#343A4A

    SONG["a new song"]:::normal
    MAKE["make once: the text of each second,<br/>the names, the keys of the page"]:::here
    PLAY["the song plays"]:::yes
    LOOK["each look: only numbers change"]:::yes
    ZERO["0 bytes of new memory"]:::yes
    
    SONG --> MAKE --> PLAY --> LOOK --> ZERO
    LOOK --> LOOK
```

---

## The code, in its places

```mermaid
%%{init: {'theme': 'base', 'themeVariables': {'primaryColor': '#EEF0F4', 'primaryBorderColor': '#343A4A', 'primaryTextColor': '#343A4A', 'lineColor': '#343A4A', 'secondaryColor': '#FFE0C2', 'tertiaryColor': '#FBD0D5'}}}%%
flowchart TB
    classDef normal fill:#EEF0F4,stroke:#343A4A,color:#343A4A
    classDef here fill:#FFE0C2,stroke:#F7893B,color:#343A4A

    DROID["MidiPlayer.Droid<br/>the app for the phone"]:::here
    WIN["MidiPlayer.Win64<br/>a small window for the PC"]:::normal
    CHECK["MidiPlayer.Check<br/>hears the PC and judges the sound"]:::normal
    SAMPLE["MidiPlayer.Sample<br/>the sample songs and the pictures"]:::normal
    FLUID["MidiPlayer.FluidSynth<br/>play, mute, voice"]:::here
    MIDI["MidiPlayer.Midi<br/>reads names and times of a song"]:::normal
    BASE["MidiPlayer<br/>log, list of songs"]:::normal
    
    DROID --> FLUID
    DROID --> MIDI
    WIN --> FLUID
    WIN --> MIDI
    CHECK --> FLUID
    FLUID --> BASE
    SAMPLE -.->|songs for the pictures| DROID
```

| No. | Folder | What it holds |
| --- | --- | --- |
| 1 | `MidiPlayer.Droid` | The app. `PlayScreen.cs` is the whole screen, and knows nothing of Android |
| 2 | `MidiPlayer.FluidSynth` | `Synth.cs`: the song, the mutes and the voices |
| 3 | `MidiPlayer.Midi` | The reader of MIDI files, for the names of the tracks and the time |
| 4 | `MidiPlayer` | The log, the last files, the list of songs |
| 5 | `MidiPlayer.Win64` | The window for Windows. It plays, with no mute and no other voice |
| 6 | `MidiPlayer.Check` | Plays a song on the PC, hears it, and says if it is right |
| 7 | `MidiPlayer.Sample` | Makes the songs of `samples`, and takes the pictures of this page |
| 8 | `MidiPlayerTest` | The tests, and the rules for the code |

---

## Put it on a phone

It wants Android 10 or later, a phone with a 64 bit ARM chip, and the
`.NET 10 SDK` with its Android part on the PC.

1. Build it, and put it on the phone:

   ```bash
   dotnet build MidiPlayer.Droid -c Release
   adb install -r MidiPlayer.Droid/bin/Release/net10.0-android/android-arm64/com.meowtoon.midiplayer-Signed.apk
   ```

2. Open the app one time. It makes its folders.
3. Put your files in them:

   ```text
   /sdcard/Android/data/com.meowtoon.midiplayer/files/MIDI
   /sdcard/Android/data/com.meowtoon.midiplayer/files/SoundFont
   ```

4. Open it again, and touch `PLAY`.

The five songs of [`samples`](samples) are good for a first try. No sound font is
in this repository. The one in the pictures is `GeneralUser GS`.

---

## Run the tests

```bash
dotnet test MidiPlayerTest
```

The tests make their own small songs and sound fonts, so they want no other file.

```mermaid
%%{init: {'theme': 'base', 'themeVariables': {'primaryColor': '#EEF0F4', 'primaryBorderColor': '#343A4A', 'primaryTextColor': '#343A4A', 'lineColor': '#343A4A', 'secondaryColor': '#FFE0C2', 'tertiaryColor': '#FBD0D5'}}}%%
flowchart TB
    classDef normal fill:#EEF0F4,stroke:#343A4A,color:#343A4A
    classDef here fill:#FFE0C2,stroke:#F7893B,color:#343A4A
    classDef yes fill:#CFF0D6,stroke:#343A4A,color:#343A4A
    classDef no fill:#FBD0D5,stroke:#DD4656,color:#343A4A

    CHANGE["a change of the code"]:::normal
    TEST{"the tests<br/>of what it does"}:::here
    RULE{"the rules<br/>for names and order"}:::here
    HOOK{"the checks<br/>of the commit"}:::here
    IN["it goes in"]:::yes
    BACK["back to the code"]:::no
    
    CHANGE --> TEST
    TEST -->|good| RULE
    RULE -->|good| HOOK
    HOOK -->|good| IN
    TEST -->|bad| BACK
    RULE -->|bad| BACK
    HOOK -->|bad| BACK
    BACK --> CHANGE
```

Run this one time for each clone, so that the checks of the commit are on:

```bash
git config core.hooksPath .githooks
```

---

## Where it stands today

As of 2026-12-31:

| No. | What | State |
| --- | --- | --- |
| 1 | The app on a real phone | It plays, and the pictures above were taken from it |
| 2 | The tests | 169, and all pass |
| 3 | Memory made while a song plays | 0 bytes in the C# code, by a test |
| 4 | Time to open the way out for the sound | 88 ms, one time, with the first `PLAY` |
| 5 | The window for Windows | It plays. It is kept as it is |

**What is not right yet.** A short noise is heard when the first song begins
after you open the app.

---

## License

Under version 2 of the [GNU General Public License](LICENSE), or any later one.

| No. | Part of others | License |
| --- | --- | --- |
| 1 | `FluidSynth` | `LGPL 2.1` |
| 2 | `Archivo Narrow`, for the keys and the name | SIL Open Font License 1.1 |
| 3 | `DotGothic16`, for the orange display | SIL Open Font License 1.1 |
