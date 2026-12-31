# Wurfauswahl im Siteswap Lab

## Ziel

Die globale Auswahl erlaubt Selfs und Pässe unabhängig voneinander. Zielpersonen
werden ausschließlich in manuellen Filtern gewählt.

## Umsetzung

- Die Auswahl zeigt zwei Gruppen, Selfs und Pässe. Die lokale Höhe verwendet die
  Anzahl aktiver Timezones. Bei einer Timezone entspricht sie der globalen Höhe.
- Selfs sind innerhalb einer Timezone möglich. Bei mehreren Timezones sind
  synchrone Pässe standardmäßig aus, asynchrone Pässe an. Bei einer Timezone
  sind Pässe standardmäßig an. Nicht mögliche Pass-Zeitabstände werden ausgeblendet.
- Der Suchlauf prüft Höhe und Empfänger gemeinsam. Automatische Null-Pass-Filter
  entfallen. Manuelle Zähl- und Musterfilter bleiben verfügbar.
- Zahlenfilter können einen Pass-Typ und optional die Zielperson auswählen.
  Die Startperson bleibt über den Geltungsbereich einstellbar.
- Die Auswahl wird im Link gespeichert. Ältere Links werden aus den bisherigen
  Höhen übernommen. Alte automatische Null-Pass-Filter werden dabei entfernt.

## Prüfung

Tests prüfen die unabhängige Auswahl, Standardwerte, die Suche und die
Zielpersonenfilter. Die Änderung betrifft das Lab mit seinem Timezone-Modell.
Der klassische Wizard behält sein bisheriges asynchrones Modell.
