<div align="center">

<img src="images/icon.png" width="72" alt="">

# Control Deck

**Macht aus einem alten Tablet oder Handy ein Bedienfeld für deinen Windows-PC.**

[English](../README.md) · [فارسی](README.fa.md) &lrm;·&lrm; [العربية](README.ar.md) · [Türkçe](README.tr.md) · **Deutsch** · [Español](README.es.md)

### [⬇ ControlDeckSetup.exe herunterladen](https://github.com/valasofc/control-deck/releases/latest/download/ControlDeckSetup.exe)

<img src="images/demo.gif" width="760" alt="Das Bedienfeld auf einem Tablet">

</div>

## Die Geschichte

Ich hatte ein altes iPad, das nicht über iOS 9 hinauskommt. Neue Apps laufen darauf nicht mehr, und es war praktisch unbrauchbar. Bildschirm und Touch waren aber noch gut, und ich wollte es schon immer wieder sinnvoll nutzen.

So wurde es zum Bedienfeld meines PCs: Es öffnet meine Programme, zeigt, wie ausgelastet der Computer ist, und erinnert mich an meine Notizen. Weil es auf einem so alten Tablet flüssig laufen musste, ist das Bedienfeld sehr leicht und funktioniert auf anderen Handys und Tablets genauso gut.

Wenn bei dir ein altes Tablet in der Schublade liegt, ist dieses Projekt für dich.

## Was es kann

| Seite | |
|---|---|
| **Apps** | Programme, Ordner, Dateien, Webseiten oder eine Gruppe von Programmen mit einem Tippen öffnen. 12, 16 oder 20 pro Seite. |
| **Seitenleiste** | Uhr, Akku, CPU, GPU und Speicher, Netzwerktempo, Helligkeit, Lautstärke, Screenshot und Sperren. Du wählst Bereiche und Reihenfolge. |
| **Notes** | Am PC mit `Strg` + `Alt` + `N` schreiben, auf dem Gerät abhaken. Erinnerungen klingeln auf dem Gerät. |
| **Tools** | Fokus-Timer, Touchpad und Tasten sowie Text zwischen Gerät und PC. |
| **Files** | PDFs, Fotos oder andere Dateien vom PC senden und auf dem Gerät öffnen. |
| **System** | Live-Diagramme für Prozessor, Grafikkarte, Speicher und Netzwerk. |
| **Manage** | Programme mit dem größten Speicherverbrauch sehen und schließen. Dazu Sleep und Restart. |
| **Games** | Tic-Tac-Toe, 2048, Snake und Memory. Sie laufen nur auf dem Gerät. |
| **Claude** | Planlimits und verbrauchte Tokens von Claude Code. Standardmäßig aus. |

Außerdem: 12 Designs, 10 Uhren, fünf Kalender (gregorianisch, persisch, islamisch, hebräisch, buddhistisch), Warnungen bei schwachem Akku, Hitze und vollem Speicher sowie Export und Import der Einstellungen. Programm und Bedienfeld sind auf Englisch.

<table>
<tr><td width="50%"><img src="images/notes.png" alt="Notizen"></td><td width="50%"><img src="images/tools.png" alt="Werkzeuge"></td></tr>
<tr><td width="50%"><img src="images/system.png" alt="System"></td><td width="50%"><img src="images/clock.png" alt="Große Uhr"></td></tr>
<tr><td width="50%"><img src="images/games.png" alt="Spiele"></td><td width="50%"><img src="images/program.png" alt="Das Programm auf dem PC"></td></tr>
</table>

## Installation

**Du brauchst** einen 64-Bit-PC mit Windows 10 oder 11 und ein Gerät mit Touchscreen und Browser im selben Netzwerk. Alles andere steckt in der Setup-Datei; auf dem Gerät wird nichts installiert.

1. [ControlDeckSetup.exe](https://github.com/valasofc/control-deck/releases/latest/download/ControlDeckSetup.exe) herunterladen und starten.
2. Die Datei ist nicht digital signiert, daher meldet Windows eventuell *Der Computer wurde durch Windows geschützt*. Wähle **Weitere Informationen**, dann **Trotzdem ausführen**. Vorher kannst du den SHA-256-Wert der Datei mit dem auf der [Release-Seite](https://github.com/valasofc/control-deck/releases/latest) vergleichen.
3. **Let devices on my Wi-Fi connect** eingeschaltet lassen. Windows fragt einmal um Erlaubnis, um eine Firewall-Regel für dein eigenes Netzwerk anzulegen.
4. Den Code im Programm mit dem Gerät scannen oder die Adresse in dessen Browser eingeben.
5. Die im Programm angezeigte PIN eingeben.
6. Damit es wie eine App aussieht:
   - **iPad und iPhone:** in Safari auf Teilen, dann *Zum Home-Bildschirm*.
   - **Android:** in Chrome das Menü ⋮ öffnen, dann *Zum Startbildschirm hinzufügen*.

**Aktualisieren:** die neuere Setup-Datei starten und **Update** wählen. Programme, Notizen und PIN bleiben erhalten.

**Anderer PC:** **Export** und **Import** auf der Seite General. Die PIN ist nicht in der Datei.

**Entfernen:** über *Installierte Apps* in den Windows-Einstellungen oder über die Seite General.

## Sicherheit

- **Nur fürs Heimnetz.** Geräte von außerhalb des lokalen Netzwerks werden abgewiesen. Gib den Port nicht im Router frei: Die Verbindung läuft über `http` und ist nicht verschlüsselt. Meide deshalb auch öffentliche WLANs.
- **Wer die PIN kennt, kann den PC steuern.** Nimm eine PIN mit mindestens 6 Ziffern. Nach 5 Fehlversuchen muss ein Gerät 5 Minuten warten.
- **Deine Daten bleiben bei dir.** Kein Konto, keine Werbung, kein Tracking. Notizen und Einstellungen bleiben auf deinem PC. Die optionale Claude-Seite nutzt deine eigene Anmeldung bei Claude Code.

## Gut zu wissen

- Getestet mit Windows 11 und einem iPad mit iOS 9.3.6. Es ist auch für Windows 10 gebaut, wurde dort aber **noch nicht getestet**; [sag mir](https://github.com/valasofc/control-deck/issues), wie es läuft.
- Auslastung und Temperatur der GPU brauchen eine NVIDIA-Karte.
- Bei manchen externen Monitoren kann Windows die Helligkeit nicht ändern; der Regler wird dann ausgeblendet.

**Das Bedienfeld öffnet sich nicht?** Prüfe, ob beide im selben Netzwerk sind, ob im Programm *Panel is on* steht und ob die Seite Connect keine Firewall-Meldung zeigt. Gast-WLANs trennen Geräte oft voneinander.

## Wie leicht ist es?

Gemessen auf einem Windows-11-Laptop mit Version 1.2.3: Programm und Server brauchen nach dem Start zusammen etwa 59 MB Arbeitsspeicher, die Seite lädt etwa 32 KB. Ein Hilfsteil mit rund 40 MB läuft nur, solange das Bedienfeld benutzt wird, und schließt sich 3 Minuten später.

## Selbst bauen

Du brauchst [Node.js](https://nodejs.org) 26 (64 Bit) im üblichen Ordner. Der C#-Compiler ist Teil von Windows, weitere Pakete sind nicht nötig.

```powershell
powershell -ExecutionPolicy Bypass -File app\package.ps1
```

Die Änderungen jeder Version stehen im [Changelog](../CHANGELOG.md) (Englisch).

## Lizenz

[MIT](../LICENSE) © 2026 Valas. Nutzen, ändern und weitergeben ist frei, solange der Copyright-Hinweis erhalten bleibt.

Die Setup-Datei enthält außerdem [Node.js](../app/node-license.txt) und die Schrift [Vazirmatn](https://github.com/rastikerdar/vazirmatn) von Saber Rastikerdar ([SIL OFL](../app/vazirmatn-license.txt)), deren Zeilenlage für alte Safari-Versionen geändert wurde. Produktnamen und Logos gehören ihren Inhabern; dieses Projekt steht in keiner Verbindung zu ihnen.
