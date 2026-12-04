# Juggling Domain Glossary

This glossary maps the concepts used in this repository's juggling domain. The mind map shows how the terms relate; the sections below provide concise definitions.

## Domain map

```mermaid
mindmap
  root((Juggling domain))
    Pattern
      Siteswap
        Throw height
        Beat
        Period
        Rotation
        Validity
        Number of objects
      Timing style
        Asynchronous
        Synchronous
        Multiplex
      Siteswap views
        Global siteswap
        Local siteswap
        Local period
        Interface
    State and movement
      State
        State representation
        Ground state
        Excited state
      State graph
        Throw transition
        Repeatable pattern
    Passing
      Pass
      Self throw
      Juggler
        Hand or limb
      Named pass
    Causal diagram
      Diagram throw
        Throw height
      Causal arrow
      Object path
        Orbit
          Orbit index
      Starting inventory
```

## 1. Patterns and notation

### Siteswap

A sequence of numbers that specifies how many beats after a throw the same object is thrown again. A sequence is valid here when its throws map to distinct landing times; its average throw value corresponds to the number of objects.

- **Throw / throw height** — A throw is represented in the model by an integer siteswap value. The value gives the time until the same object is thrown again and, together with the beat grid, determines its landing time.
- **Beat** — A position in the time grid used to write siteswap values. In an asynchronous solo siteswap, each beat represents one throw or an empty moment.
- **Period** — The number of beats after which a siteswap sequence repeats. The code also distinguishes the local period, which describes repetition from one juggler's perspective in a multi-juggler pattern.
- **Validity** — A siteswap is valid if each throw lands on a different beat; mathematically, `(index + throw height) modulo period length` must be pairwise distinct. This prevents two throws from claiming the same landing slot.
- **Number of objects** — The average throw height of a periodic sequence gives the number of juggling objects it requires. The code calculates this average in `NumberOfObjects`.
- **Rotation** — A rotation shifts the starting point of a periodic siteswap sequence without changing the cyclic sequence itself. It lets the code examine different starting phases of the same pattern.

### Timing styles and notation extensions

- **Asynchronous pattern** — A pattern in which throws happen at different times in alternation. This corresponds to the linear, beat-by-beat siteswap sequence used by the core model.
- **Synchronous pattern** — A pattern in which both hands throw at the same time; common siteswap notation puts the simultaneous values in parentheses, for example `(4,4)`. The core `Siteswap` sequence in this repository models a linear sequence of individual throw values instead.
- **Multiplex** — Multiple objects are thrown simultaneously from the same hand; common notation puts their throw values in square brackets, for example `[33]`. The core integer `Siteswap` model represents individual throw values, so multiplex notation is an extension of that basic model.

### Views of a multi-juggler pattern

- **Global siteswap** — A shared sequence of throw heights across the hands of all participating jugglers. Each position is a global beat; hand ordering follows the diagram convention used by the project.
- **Local siteswap** — The sequence seen by one juggler in a global passing siteswap. Local throw heights are scaled by the number of jugglers and can therefore include fractions such as `4.5`.
- **Local period** — The repetition length of a global pattern from one juggler's perspective. When the global period is divisible by the number of jugglers, the local period is that quotient.
- **Interface** — The landing order of a siteswap: the throw values listed in the order their objects arrive rather than the order they were thrown. For example, `53` has the catch order `35`.

## 2. State and movement

- **State** — A sequence of occupied and free future landing times; in code, a set bit marks a time at which an object is scheduled to land. A throw advances the state by one beat and reserves its landing time.
- **State representation** — The binary string for a `State` shows occupied times as `1` and free times as `0`. It is a compact internal representation of the landing schedule.
- **Ground state** — `State.GroundState(n)` creates a bit mask with the next `n` landing times occupied, representing the regular starting distribution for `n` objects. For a siteswap, the code classifies a pattern as ground state when no throw requires a rethrow before its regular landing.
- **Excited state** — In the code, a siteswap is “excited” when it does not pass the ground-state check. The term therefore describes a state or starting configuration, rather than every unusual rotation of a pattern.
- **State graph** — A directed graph whose nodes are states and whose edges are possible throws. Closed paths in the graph describe repeatable throw patterns.
- **Transition** — A sequence of throws that takes one siteswap or state to another. The code also uses this term for causal links between diagram throws.

## 3. Passing and people

- **Passing** — A throw whose target is another juggler. In a global siteswap, whether a throw counts as a pass is determined from its height and the number of jugglers.
- **Self throw** — A throw that stays with the same juggler. `PassOrSelf` is the code's classification of a throw as either a pass or a self throw.
- **Juggler** — A person whose hands are modeled as throw and catch locations in a pattern. Passing diagrams associate hands with a person and use this relationship to resolve throw targets.
- **Hand / limb** — A location where an object is thrown or caught. The diagram models associate each hand with a person; JIF uses the more general term “limb” for limb positions.
- **Named pass** — A readable label such as “Zip” or “Hold” associated with a global throw height based on the number of jugglers. If no label matches, the interface displays the local throw height.

## 4. Causal diagrams and object paths

- **Causal diagram** — A time-based representation of throw events and the causal connections that explain when an object must be thrown again. In this project it also serves as an input and result representation for passing patterns.
- **Diagram throw height** — The distance in beats until the same object is thrown again, expressed on the global hand/beat scale. The geometric arrow in a diagram can have a different length from this height.
- **Causal arrow** — A connection from one throw to the next throw of the same object. Its length represents the available time until the next throw; in the siteswap diagrams it is calculated as throw height minus the number of hands.
- **Orbit** — A cyclic path of beat positions followed by an object as a siteswap repeats. The code decomposes siteswaps into orbits using `index → (index + throw height) modulo period length`.
- **Orbit index** — An identifier that assigns throws to the same orbit. Diagrams and JIF can use it to group or color object paths.
- **Starting inventory (Start Props)** — The number of objects initially present at each hand. The causal starting inventory is calculated from periodic object paths and incoming arrows.

## Sources

- [Siteswap notation used in Juggling Lab](https://jugglinglab.org/html/ssnotation.html) — Notation conventions and limitations of siteswap descriptions.
- [Siteswap state diagrams](https://users.mai.liu.se/~hanlu09/juggling/siteswap-states.pdf) — States, ground states, and excited states.
- [The Juggling Edge: Understanding siteswap juggling patterns](https://it.jugglingedge.com/help/siteswapnotes.php) — Explanations of object count and multiplex siteswaps.
- Implementation details: `Siteswap.Details/Siteswap.cs`, `Siteswap.Details/StateDiagram/State.cs`, and `Siteswap.Details/CausalDiagram/`.
