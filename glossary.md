# Juggling Domain Glossary

This glossary defines concepts used in this repository's juggling domain.

## Patterns and notation

- **Word:** Pattern
  **Alias:** Muster
  **Description:** A juggling pattern is a structured sequence of actions performed by one or more jugglers.
- **Word:** Juggler
  **Alias:** —
  **Description:** A person who performs juggling actions as part of a pattern.
- **Word:** Throw
  **Alias:** —
  **Description:** A throw is an action that moves an object between limbs, including back to the same limb. It can be represented as an arrow in a causal diagram.
- **Word:** Causal diagram
  **Alias:** —
  **Description:** A causal diagram describes which throw causes another throw.

### Siteswap

- **Word:** Siteswap
  **Alias:** —
  **Description:** A class of juggling patterns that describes a sequence of throws, defined by their height.

- **Word:** Beat
  **Alias:** —
  **Description:** An action point for a juggler. Beats can be considered locally for each juggler or globally across all jugglers.
- **Word:** Local beat
  **Alias:** —
  **Description:** A beat belonging to a specific juggler.
- **Word:** Global beat
  **Alias:** —
  **Description:** The union of all local beats.
- **Word:** Period
  **Alias:** —
  **Description:** The repetition period of the throws in a pattern. A global period describes when the global sequence of throws repeats; a local period describes when the throws of one juggler's local pattern repeat.
- **Word:** Validity
  **Alias:** —
  **Description:** A pattern is valid if every node in its causal diagram has the same in-degree and out-degree.

### Throw timing and notation extensions

- **Word:** Asynchronous
  **Alias:** —
  **Description:** Describes throws from different limbs that happen at different times, whether they belong to the same juggler or to different jugglers.
- **Word:** Synchronous
  **Alias:** —
  **Description:** Describes throws from different limbs that happen at the same time, whether they belong to the same juggler or to different jugglers.
- **Word:** Multiplex
  **Alias:** —
  **Description:** Multiple objects are thrown simultaneously from the same limb; common notation puts their throw values in square brackets, for example `[33]`.

### Views of a multi-juggler pattern

- **Word:** Global siteswap
  **Alias:** N-handed siteswap
  **Description:** A siteswap where the throws are distributed across n hands.
- **Word:** Local siteswap
  **Alias:** —
  **Description:** The throws made by one juggler within a multi-juggler siteswap.
- **Word:** Interface
  **Alias:** —
  **Description:** The incoming throws ordered by landing sequence, for a pattern or an individual juggler.

## State and movement

- **Word:** State
  **Alias:** —
  **Description:** A state maps future beats to the number of objects scheduled to land there.
- **Word:** Ground state
  **Alias:** —
  **Description:** A pattern is in a ground state if it can be started from its regular starting state without transition throws.
- **Word:** Excited state
  **Alias:** —
  **Description:** A pattern is in an excited state if it is not in a ground state and requires transition throws to enter from its regular starting state.
- **Word:** State graph
  **Alias:** —
  **Description:** A state graph connects states through the throws that can move between them.
- **Word:** Transition
  **Alias:** —
  **Description:** A sequence of throws that connects two patterns and can be used to enter or leave a pattern.

## Passing and people

- **Word:** Passing
  **Alias:** —
  **Description:** Passing is the exchange of objects between two or more jugglers through throws.
- **Word:** Pass
  **Alias:** —
  **Description:** A pass is a throw that lands with another juggler.
- **Word:** Self throw
  **Alias:** Self
  **Description:** A self throw is a throw in which the object lands with the same juggler.
- **Word:** Limb
  **Alias:** —
  **Description:** A body part used as a throwing or catching location; it can be a hand or another body part.

## Causal diagrams and object paths

- **Word:** Causal arrow
  **Alias:** —
  **Description:** An arrow representing a throw and showing which later throw it causes.
- **Word:** Orbit
  **Alias:** —
  **Description:** The repeating path followed by an object through a pattern.
- **Word:** Starting distribution
  **Alias:** —
  **Description:** The distribution of objects across limbs at the start of a pattern, including excited states.

## Sources

- [Siteswap notation used in Juggling Lab](https://jugglinglab.org/html/ssnotation.html) — Notation conventions and limitations of siteswap descriptions.
- [Siteswap state diagrams](https://users.mai.liu.se/~hanlu09/juggling/siteswap-states.pdf) — States, ground states, and excited states.
- [The Juggling Edge: Understanding siteswap juggling patterns](https://it.jugglingedge.com/help/siteswapnotes.php) — Explanations of object count and multiplex siteswaps.
- Implementation details: `Siteswap.Details/Siteswap.cs`, `Siteswap.Details/StateDiagram/State.cs`, and `Siteswap.Details/CausalDiagram/`.
