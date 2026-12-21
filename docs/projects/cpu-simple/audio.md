# Audio Processing Unit (APU)

This document describes the architecture of the minimal version of the audio chip: its register interface, oscillator model, envelope, and filter. It is the authoritative reference for all audio design decisions.

---

## Overview

The APU is a single-voice synthesizer. It produces one audio stream based on four write-only MMIO registers. The CPU has no way to read back APU state; the registers are fire-and-forget.

The APU is minimal by design — the same philosophy as the `Minimal8Bit` PPU configuration. It provides enough capability to produce music and sound effects without requiring complex runtime management.

---

## MMIO registers

All four registers are **write-only**. The APU occupies 4 MMIO slots (relative offsets `0x00–0x03`). See `mmio.md` for the full address map.

| Rel offset | Name | Bits | Description |
|------------|------|------|-------------|
| `0x00` | `AUDNOTE` | `[7]` gate, `[6:0]` MIDI note | Gate and pitch |
| `0x01` | `AUDENV` | `[7:4]` attack, `[3:0]` release | Envelope timing |
| `0x02` | `AUDFLT` | `[7]` filter mode, `[6:0]` cutoff (MIDI note) | Filter cutoff |
| `0x03` | `AUDCTL` | `[7]` filter slope, `[6]` filter type, `[5:4]` pulse width, `[3:0]` gain/sustain | Oscillator and filter control |

---

## Oscillator

The APU produces a **pulse wave** (square wave with variable duty cycle). Pulse width is set by bits `[5:4]` of `AUDCTL`:

| `PW[1:0]` | Duty cycle |
|-----------|------------|
| `00` | 6.25% |
| `01` | 12.5% |
| `10` | 25% |
| `11` | 50% (square wave) |

Pitch is determined by the MIDI note value in bits `[6:0]` of `AUDNOTE`. The standard formula maps MIDI note N to frequency:

```
f = 440 × 2^((N − 69) / 12)   Hz
```

MIDI note 0 maps to ~8 Hz; note 127 maps to ~12,544 Hz. Note 69 = A4 = 440 Hz. Integer truncation is applied: the result is stored as an `int` (Hz).

---

## Gate

Bit `[7]` of `AUDNOTE` is the **gate**.

- **Gate high (1):** the envelope enters the attack phase and the oscillator runs. Writing a new note value to `AUDNOTE` while the gate is already high changes the pitch immediately without restarting the envelope — the note glides to the new pitch at the current amplitude. This enables legato and portamento effects.
- **Gate low (0):** the envelope enters the release phase, falling from its current level. Once release completes the oscillator output is silent. The gate must be brought high again to trigger a new note.

To retrigger a note (restart the envelope from zero), write `AUDNOTE` with gate=0, wait for the next frame, then write it again with gate=1 and the new note value.

The wait is required: audio is generated in a batch at the end of each video frame (see [Emulator integration](#emulator-integration)), so the envelope only sees the register values left at the end of the frame. A gate=0 write followed by gate=1 within the same frame goes unnoticed, and the envelope carries on as if the gate had stayed high.

---

## Envelope (ASR)

The APU uses an **Attack–Sustain–Release** (ASR) envelope, not ADSR. There is no separate decay phase; amplitude rises during attack and holds at the sustain level until the gate drops.

```
amplitude
   ▲                sustain
   │   '   ─────────────────────────
   │   '  /                         '\
   │   ' /attack               release\
   │   '/                           '  \
   └───└────────────────────────────└─────►time
    gate high                   gate low
```

- **Attack** (`AUDENV[7:4]`, 4 bits, upper nibble): time to rise from 0 to the sustain level after the gate goes high.
- **Sustain** (`AUDCTL[3:0]`, 4 bits): amplitude level held after attack completes, until the gate drops.
- **Release** (`AUDENV[3:0]`, 4 bits, lower nibble): time to fall to 0 after the gate drops.

The envelope uses **linear ramps** (not exponential). Internally it produces a level between 0 and 1, which is then multiplied by the sustain level.

### Gate changes

Attack and release times are counted from the last gate change.

| Gate change | Behavior |
|-------------|----------|
| Goes high | The level restarts from 0, even if a release was still in progress. It reaches 1 after the attack time. |
| Drops during sustain | The level falls from 1 to 0 over the release time. |
| Drops during attack | The level falls from the value reached so far, without ever reaching 1. The fall still takes the full release time, so its slope is gentler. |

Before the first gate-high, the envelope is silent.

### Changing the timing mid-note

`AUDENV` can be written at any time. A new duration covers the **whole phase, including the time already elapsed**: the level continues linearly from its current value, with its slope adjusted so that the phase ends when the total elapsed time equals the new duration.

| Change | During attack | During sustain | During release |
|--------|---------------|----------------|----------------|
| Longer attack | Rises more slowly from the current level | No effect | No effect |
| Shorter attack | Rises faster from the current level | No effect | No effect |
| Attack no longer than the elapsed time | Jumps to 1 | No effect | No effect |
| Longer release | No effect | No effect | Falls more slowly from the current level |
| Shorter release | No effect | No effect | Falls faster from the current level |
| Release no longer than the elapsed time | No effect | No effect | Jumps to 0 |

"No effect" applies to the current phase only: the new value is used the next time that phase starts.

For example, with a 1.0 s attack changed to 0.5 s after 0.25 s, the level is at 0.25 when the change occurs, and rises to 1 over the remaining 0.25 s.

### Attack times (seconds)

The 4-bit attack value indexes into a SID-derived lookup table:

| Value | 0 | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 | 10 | 11 | 12 | 13 | 14 | 15 |
|-------|------|------|------|------|------|------|------|------|-----|------|-----|-----|-----|-----|-----|-----|
| Seconds | 0.002 | 0.008 | 0.016 | 0.024 | 0.038 | 0.056 | 0.068 | 0.080 | 0.1 | 0.24 | 0.5 | 0.8 | 1.0 | 3.0 | 5.0 | 8.0 |

### Release times (seconds)

The 4-bit release value indexes into a SID-derived lookup table:

| Value | 0 | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 | 10 | 11 | 12 | 13 | 14 | 15 |
|-------|------|------|------|------|------|------|------|------|-----|------|-----|-----|-----|-----|-----|-----|
| Seconds | 0.006 | 0.024 | 0.048 | 0.072 | 0.114 | 0.168 | 0.204 | 0.24 | 0.3 | 0.75 | 1.5 | 2.4 | 3.0 | 9.0 | 15.0 | 24.0 |

### Sustain level

The 4-bit sustain nibble is converted linearly to a `[0.0, 1.0]` amplitude multiplier:

```
sustain_level = nibble / 15
```

`0x0` = silent (0.0), `0xF` = maximum (1.0). The sustain level acts as the peak the attack ramps toward and the starting level for a release from sustain. Because it scales the whole envelope, writing a new sustain level mid-note changes the amplitude immediately, in any phase.

---

## Filter

The filter is a biquad **low-pass** or **high-pass** filter. Frequencies above (LP) or below (HP) the cutoff are attenuated.

### Cutoff frequency

Bit `[7]` of `AUDFLT` selects the filter mode:

| `AUDFLT[7]` | Mode |
|-------------|------|
| `0` | Fixed cutoff — the cutoff stays at the value written to `AUDFLT[6:0]`, regardless of the gate. The envelope only controls the amplitude |
| `1` | ASR-modulated cutoff — the envelope controls both the amplitude and the cutoff, which follows the envelope level from 0 up to the written value and back |

The ASR-modulated mode is modeled after a **low-pass gate**, where a single control signal drives both the amplitude and the filter cutoff: with the low-pass filter, a note gets darker as it fades out, not just quieter. This is why the note and the filter share **one envelope** instead of having separate ones.

What they share is the envelope level between 0 and 1, before sustain is applied:

```
amplitude = level × sustain_level
cutoff    = level × written cutoff (Hz)
```

The sustain level therefore has no effect on the cutoff. This departs from a real low-pass gate, where a quieter note is also darker, but it keeps volume and tone independent. To darken a quiet note, write a lower cutoff to `AUDFLT`.

The cutoff frequency is expressed as a **MIDI note value** (`[6:0]`, 0–127), converted with the same formula as pitch. This keeps the filter musically in tune with the oscillator.

### Filter type

Bit `[6]` of `AUDCTL` selects the filter type:

| `AUDCTL[6]` | Mode |
|-------------|------|
| `0` | Low pass filter |
| `1` | High pass filter |

### Filter slope

Bit `[7]` of `AUDCTL` selects the filter slope:

| `AUDCTL[7]` | Mode |
|-------------|------|
| `0` | 2 pole (12 dB/octave) |
| `1` | 4 pole (24 dB/octave) |

The filter is implemented as a Direct Form II Transposed biquad (numerically stable). The 24 dB/octave slope cascades two biquad stages.

---

## Register interaction summary

| Action | Registers written |
|--------|-------------------|
| Start a note | `AUDENV` (timing), `AUDCTL` (PW, gain, filter), `AUDFLT` (filter cutoff), then `AUDNOTE` with gate=1 |
| Change pitch without retriggering | `AUDNOTE` with gate=1 and new note value |
| Stop a note (enter release) | `AUDNOTE` with gate=0 (note value ignored on release) |
| Retrigger (restart envelope) | `AUDNOTE` with gate=0, then on the next frame gate=1 with new note value |
| Change attack/release mid-note | `AUDENV` (see [Changing the timing mid-note](#changing-the-timing-mid-note)) |
| Sweep filter manually | Write new value to `AUDFLT` mid-note (fixed mode only) |

---

## Emulator integration

The APU is automatically enabled whenever the PPU is active (`--vram` flag). Two optional flags configure audio output:

| Flag | Config key | Default | Description |
|------|------------|---------|-------------|
| `--sample-rate HZ` | `SampleRate` | `44100` | Output sample rate in Hz |
| `--buffer-size N` | `AudioBufferSize` | `1024` | Raylib audio stream buffer size (samples) |

Neither flag can be used without `--vram`. The CPU clock rate used internally by the APU is derived from the PPU configuration at startup (`TotalScanlines × CyclesPerScanline / PpuCyclesPerCpuCycle × 60 fps`) and is not user-configurable.

Audio samples are generated in a batch at the end of each video frame (after PPU `FrameReady` fires). Raylib consumes one buffer's worth of samples per frame via `IsAudioStreamProcessed` / `UpdateAudioStream`.

### emulator.json example

```json
{
  "vram": 256,
  "SampleRate": 44100,
  "AudioBufferSize": 1024
}
```

---

## What is not in scope

- Multiple voices / polyphony
- Noise channel or triangle wave
- DMA-based sample playback
- Per-voice volume (gain/sustain is the only amplitude control)
- Hardware mixing (single voice means no mixing needed)
