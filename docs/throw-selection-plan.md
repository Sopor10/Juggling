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

## Kompakte Anzeige

Die Auswahl verwendet kleine Schaltflächen. Namen stehen ohne zusätzliche
Höhenangabe oder den Zusatz „Pass“ in der jeweiligen Gruppe. Leer heißt „0“.
Bei zwei Timezones heißen die globalen Höhen 3 und 5 „Tak“ und „Zap“.
Synchrone Pässe heißen „1p“, „2p“, „3p“ usw. Für Höhen ohne Namen bleibt
die lokale Zahl sichtbar. Der Tooltip zeigt die lokale Höhe.

## Standard bei einer Timezone

Für rein synchrone Muster sind Zip, Hold, Single und Double sowie 3p und 4p
aktiv. Alle übrigen Würfe sind zunächst aus. Bei begrenzter Maximalhöhe
werden nur die verfügbaren Würfe angeboten.

## Pässe zwischen Feedees

Der Schalter ist bei neuen Einstellungen aus. Er erlaubt Pässe zwischen
Feedees und zeigt die synchronen Passhöhen 1p, 2p usw. an. Im Lab gilt Person A
als Feeder, die übrigen Personen als Feedees. Pässe mit A bleiben möglich.
Die Auswahl der Höhen bleibt beim Ausschalten erhalten. Ältere Links mit
gespeicherter Wurfauswahl behalten die bisherige Passfreigabe.
