# Glossar der Jonglierdomäne

Dieses Glossar beschreibt die Fachbegriffe, wie sie im Domain- und Generatorcode dieses Repositories verwendet werden. Die Siteswap-Notation ist eine kompakte Beschreibung von Wurfzeitpunkten; Handhaltung, Flugbahn und Ausführung sind damit allein nicht festgelegt.

## Muster und Siteswap

- **Siteswap** – Eine Zahlenfolge, die festlegt, wie viele Beats nach einem Abwurf derselbe Gegenstand wieder geworfen wird. Gültig ist eine Folge hier, wenn ihre Würfe auf unterschiedliche Landungszeitpunkte abbilden; die mittlere Wurfhöhe entspricht der Gegenstandszahl.
- **Wurf / Wurfhöhe** – Ein Wurf wird im Modell durch seinen ganzzahligen Siteswap-Wert beschrieben. Der Wert gibt die Zeit bis zum nächsten Wurf desselben Gegenstands an und bestimmt zusammen mit dem Beat-Raster den Landungszeitpunkt.
- **Beat** – Eine Position im zeitlichen Raster, in dem die Siteswap-Werte notiert sind. Bei einem asynchronen Solo-Siteswap steht jeder Beat für einen einzelnen Wurf oder einen leeren Moment.
- **Periode** – Die Anzahl der Beats, nach der sich eine Siteswap-Folge wiederholt. Der Code unterscheidet davon die lokale Periode, die bei mehreren Jongleur:innen die Wiederholung aus der Perspektive einer Person beschreibt.
- **Gültiger Siteswap** – Ein Siteswap ist gültig, wenn jeder Wurf auf einen anderen Landungsbeat fällt; rechnerisch sind die Werte `(Index + Wurfhöhe) modulo Periodenlänge` paarweise verschieden. Dadurch wird kein Landungsplatz doppelt belegt.
- **Gegenstandszahl** – Die durchschnittliche Wurfhöhe einer periodischen Folge gibt die Anzahl der dafür benötigten Jongliergegenstände an. Im Code wird dieser Mittelwert von `NumberOfObjects` berechnet.
- **Rotation** – Eine Rotation verschiebt den Startpunkt einer periodischen Siteswap-Folge, ohne die zyklische Folge selbst zu ändern. So können unterschiedliche Startphasen desselben Musters betrachtet werden.
- **Ground State (Grundzustand)** – Ein Zustand, in dem die Gegenstände im üblichen Muster ohne zusätzliche Umverteilung weitergeworfen werden können. Im Siteswap-Modell des Repos gilt ein Siteswap als Ground State, wenn kein Wurf einen erneuten Wurf vor der regulären Landung erfordert.
- **Excited State (angeregter Zustand)** – Ein Siteswap ist im Code „excited“, wenn er nicht den Ground-State-Test besteht. Der Begriff bezeichnet damit eine Zustands-/Startkonfiguration, nicht pauschal jede ungewöhnliche Musterrotation.
- **Multiplex** – Mehrere Gegenstände werden gleichzeitig von derselben Hand geworfen; in üblicher Notation stehen die Wurfwerte dafür in eckigen Klammern, etwa `[33]`. Die aktuelle ganzzahlige Siteswap-Domäne bildet einzelne Wurfwerte ab; Multiplex-Notation ist daher eine Erweiterung des Grundmodells.
- **Synchrones Muster** – Ein Muster, bei dem beide Hände gleichzeitig werfen; verbreitete Siteswap-Notation setzt die gleichzeitigen Werte in Klammern, etwa `(4,4)`. Die zentrale `Siteswap`-Folge dieses Repos modelliert dagegen eine lineare Folge einzelner Wurfwerte.
- **Asynchrones Muster** – Ein Muster, bei dem die Hände abwechselnd zu unterschiedlichen Zeitpunkten werfen. Es entspricht der linearen, beatweisen Siteswap-Folge, die das Kernmodell verwendet.

## Zustände und Übergänge

- **Zustand (State)** – Eine Folge belegter und freier zukünftiger Landungszeitpunkte; im Code kennzeichnet ein gesetztes Bit einen Zeitpunkt, an dem ein Gegenstand landen soll. Ein Wurf verschiebt den Zustand um einen Beat und reserviert seinen Landungszeitpunkt.
- **Zustandsdarstellung** – Die binäre Zeichenfolge eines `State` zeigt belegte Zeitpunkte als `1` und freie als `0`. Sie ist eine kompakte interne Darstellung der Landungsplanung.
- **Ground State eines Zustands** – `State.GroundState(n)` erzeugt die Bitmaske mit den nächsten `n` Landungszeitpunkten belegt. Das ist die reguläre Ausgangsverteilung für `n` Gegenstände im Zustandsgraphen.
- **Zustandsgraph** – Ein gerichteter Graph, dessen Knoten Zustände und dessen Kanten mögliche Würfe sind. Geschlossene Pfade im Graphen beschreiben wiederholbare Wurfmuster.
- **Übergang (Transition)** – Eine Folge von Würfen, die einen Siteswap oder Zustand in einen anderen überführt. Der Code verwendet den Begriff sowohl für Übergänge zwischen Siteswaps als auch für kausale Verbindungen zwischen Diagrammwürfen.
- **Interface** – Die Landungsreihenfolge eines Siteswaps, also die Folge der Wurfhöhen nach ihrer Ankunft statt nach ihrem Abwurf. Beispielsweise wird aus `53` die Catch-Reihenfolge `35`.

## Passing und Jongleur:innen

- **Passing** – Ein Wurf, dessen Ziel eine andere jonglierende Person ist. Ob ein Wurf als Pass gilt, wird im globalen Siteswap anhand der Wurfhöhe und der Anzahl der Jongleur:innen bestimmt.
- **Self (Selbstwurf)** – Ein Wurf, der bei derselben Person bleibt. `PassOrSelf` ist die im Code verwendete Einteilung eines Wurfs in Pass oder Selbstwurf.
- **Globaler Siteswap** – Eine gemeinsame Folge von Wurfhöhen über die Hände aller beteiligten Personen. Die Wurfposition ist dabei der globale Beat; die Handreihenfolge folgt der Diagrammkonvention des Projekts.
- **Lokaler Siteswap** – Die Folge, die eine einzelne Person aus einem globalen Passing-Siteswap sieht. Die lokalen Wurfhöhen werden durch die Zahl der Jongleur:innen skaliert und können deshalb Bruchteile wie `4.5` enthalten.
- **Lokale Periode** – Die Wiederholungsdauer aus Sicht einer Person in einem globalen Muster. Wenn die globale Periode durch die Jongleur:innenzahl teilbar ist, ist die lokale Periode der entsprechende Quotient.
- **Jongleur:in (Juggler)** – Eine Person, deren Hände als Wurf- und Fangorte im Muster modelliert werden. Passing-Diagramme ordnen Hände einer Person zu und verwenden diese Zuordnung für Wurfziele.
- **Hand / Limb** – Ein Ort, an dem ein Gegenstand geworfen oder gefangen wird. Die Diagrammmodelle verknüpfen jede Hand mit einer Person; in JIF wird der allgemeinere Begriff „Limb“ für Gliedmaßenpositionen verwendet.
- **Pass-Name** – Eine lesbare Bezeichnung wie „Zip“ oder „Hold“, die einer globalen Wurfhöhe abhängig von der Jongleur:innenzahl zugeordnet wird. Wenn kein Name passt, zeigt die Oberfläche die lokale Wurfhöhe.

## Kausale Diagramme und Orbits

- **Kausaldiagramm** – Eine zeitliche Darstellung von Wurfpunkten und den kausalen Verbindungen, die erklären, wann ein Gegenstand weitergeworfen werden muss. Im Projekt dient es auch als Eingabe und Ergebnisrepräsentation für Passing-Muster.
- **Kausaler Pfeil** – Eine Verbindung vom vorherigen zum nächsten Wurf desselben Gegenstands. Seine Länge beschreibt die verfügbare Zeit bis zum nächsten Wurf; in den Siteswap-Diagrammen wird dafür die Höhe abzüglich der Zahl der Hände verwendet.
- **Wurfhöhe im Diagramm** – Der Abstand in Beats bis zum erneuten Wurf desselben Gegenstands, ausgedrückt in der globalen Hand-/Beat-Skala. Der geometrische Pfeil im Diagramm kann eine andere Länge als diese Höhe haben.
- **Orbit** – Ein zyklischer Pfad von Beatpositionen, den ein Gegenstand beim wiederholten Durchlaufen eines Siteswaps nimmt. Der Code zerlegt Siteswaps anhand der Abbildung `Index → (Index + Wurfhöhe) modulo Periodenlänge` in solche Orbits.
- **Orbit-Index** – Eine Kennung, die Würfe demselben Orbit zuordnet. In Diagrammen und JIF kann sie zur Gruppierung oder Einfärbung der Gegenstandspfade dienen.
- **Startbestand (Start Props)** – Die Anzahl der Gegenstände, die zu Beginn an jeder Hand vorhanden sind. Der kausale Startbestand wird aus periodischen Gegenstandspfaden und den eingehenden Pfeilen berechnet.

## Quellen

- [Siteswap notation used in Juggling Lab](https://jugglinglab.org/html/ssnotation.html) – Notationskonventionen und Grenzen der Siteswap-Beschreibung.
- [Siteswap state diagrams](https://users.mai.liu.se/~hanlu09/juggling/siteswap-states.pdf) – Zustände, Ground States und angeregte Zustände.
- [The Juggling Edge: Understanding siteswap juggling patterns](https://it.jugglingedge.com/help/siteswapnotes.php) – Erklärung zu Gegenstandszahl und Multiplex-Siteswaps.
- Implementierungsdetails: `Siteswap.Details/Siteswap.cs`, `Siteswap.Details/StateDiagram/State.cs` und `Siteswap.Details/CausalDiagram/`.
