<div align="center">

<img src="images/icon.png" width="72" alt="">

# Control Deck

**Convierte una tableta o un teléfono antiguo en un panel de control para tu PC con Windows.**

[English](../README.md) · [فارسی](README.fa.md) &lrm;·&lrm; [العربية](README.ar.md) · [Türkçe](README.tr.md) · [Deutsch](README.de.md) · **Español**

### [⬇ Descargar ControlDeckSetup.exe](https://github.com/valasofc/control-deck/releases/latest/download/ControlDeckSetup.exe)

<img src="images/demo.gif" width="760" alt="El panel en una tableta">

</div>

## La historia

Tenía un iPad antiguo que no pasa de iOS 9. Las aplicaciones nuevas ya no funcionan en él y era prácticamente inservible, pero la pantalla y el tacto seguían bien, y siempre quise volver a darle uso.

Así se convirtió en el panel de control de mi PC: abre mis aplicaciones, muestra lo ocupado que está el ordenador y me recuerda mis notas. Como tenía que ir fluido en una tableta tan antigua, el panel es muy ligero y funciona igual de bien en otros teléfonos y tabletas.

Si tienes una tableta vieja en un cajón, este proyecto es para ti.

## Qué hace

| Página | |
|---|---|
| **Apps** | Abre aplicaciones, carpetas, archivos, sitios web o un grupo de aplicaciones con un toque. 12, 16 o 20 por página. |
| **Panel lateral** | Reloj, batería, CPU, GPU y memoria, velocidad de red, brillo, volumen, captura de pantalla y bloqueo. Tú eliges los bloques y su orden. |
| **Notes** | Escribe en el PC con `Ctrl` + `Alt` + `N` y márcalas en el dispositivo. Los recordatorios suenan en el dispositivo. |
| **Tools** | Temporizador de concentración, panel táctil y teclas, y texto entre el dispositivo y el PC. |
| **Files** | Envía un PDF, fotos o cualquier archivo desde el PC y ábrelo en el dispositivo. |
| **System** | Gráficos en vivo del procesador, la tarjeta gráfica, la memoria y la red. |
| **Manage** | Mira qué aplicaciones usan más memoria y ciérralas. También Sleep y Restart. |
| **Games** | Tres en raya, 2048, Snake y Memory. Solo se ejecutan en el dispositivo. |
| **Claude** | Límites del plan y tokens usados por Claude Code. Desactivado de forma predeterminada. |

Además: 12 temas, 10 relojes, cinco calendarios (gregoriano, persa, islámico, hebreo y budista), avisos de batería baja, calor y memoria llena, y exportación e importación de tu configuración. El programa y el panel están en inglés.

<table>
<tr><td width="50%"><img src="images/notes.png" alt="Notas"></td><td width="50%"><img src="images/tools.png" alt="Herramientas"></td></tr>
<tr><td width="50%"><img src="images/system.png" alt="Sistema"></td><td width="50%"><img src="images/clock.png" alt="Reloj grande"></td></tr>
<tr><td width="50%"><img src="images/games.png" alt="Juegos"></td><td width="50%"><img src="images/program.png" alt="El programa en el PC"></td></tr>
</table>

## Instalación

**Necesitas** un PC de 64 bits con Windows 10 u 11 y un dispositivo con pantalla táctil y navegador en la misma red. Todo lo demás está en el instalador; en el dispositivo no se instala nada.

1. Descarga [ControlDeckSetup.exe](https://github.com/valasofc/control-deck/releases/latest/download/ControlDeckSetup.exe) y ejecútalo.
2. El archivo no tiene firma digital, así que Windows puede mostrar *Windows protegió su PC*. Elige **Más información** y luego **Ejecutar de todas formas**. Antes puedes comparar el SHA-256 del archivo con el de la [página de la versión](https://github.com/valasofc/control-deck/releases/latest).
3. Deja activado **Let devices on my Wi-Fi connect**. Windows pide permiso una vez para añadir una regla de firewall para tu propia red.
4. Escanea el código del programa con tu dispositivo o escribe la dirección en su navegador.
5. Introduce el PIN que muestra el programa.
6. Para que parezca una aplicación:
   - **iPad y iPhone:** en Safari toca Compartir y luego *Añadir a pantalla de inicio*.
   - **Android:** en Chrome abre el menú ⋮ y luego *Añadir a pantalla de inicio*.

**Actualizar:** ejecuta el instalador más reciente y elige **Update**. Se conservan tus aplicaciones, notas y PIN.

**Otro PC:** usa **Export** e **Import** en la página General. El PIN no está en el archivo.

**Desinstalar:** desde *Aplicaciones instaladas* en la configuración de Windows o desde la página General.

## Seguridad

- **Solo para tu red doméstica.** Se rechazan los dispositivos de fuera de tu red local. No abras el puerto en el router: la conexión es `http`, sin cifrar, así que evita también las redes Wi-Fi públicas.
- **Quien tenga tu PIN puede controlar el PC.** Usa un PIN de 6 cifras o más. Tras 5 intentos fallidos, el dispositivo debe esperar 5 minutos.
- **Tus datos se quedan contigo.** Sin cuenta, sin publicidad y sin rastreo. Las notas y los ajustes se quedan en tu PC. La página opcional de Claude usa tu propia sesión de Claude Code.

## Conviene saber

- Probado en Windows 11 y en un iPad con iOS 9.3.6. También está hecho para Windows 10, pero **aún no se ha probado allí**; [cuéntame](https://github.com/valasofc/control-deck/issues) qué tal te va.
- El uso y la temperatura de la GPU requieren una tarjeta NVIDIA.
- Algunos monitores externos no permiten que Windows cambie su brillo; en ese caso el control se oculta.

**¿El panel no se abre?** Comprueba que ambos estén en la misma red, que el programa diga *Panel is on* y que la página Connect no muestre un aviso del firewall. Las redes Wi-Fi de invitados suelen aislar los dispositivos entre sí.

## ¿Cuánto pesa?

Medido en un portátil con Windows 11 y la versión 1.2.3: unos 59 MB de memoria tras el inicio entre el programa y su servidor, y unos 32 KB para cargar la página. Un componente auxiliar de unos 40 MB funciona solo mientras se usa el panel y se cierra 3 minutos después.

## Compilarlo tú mismo

Necesitas [Node.js](https://nodejs.org) 26 de 64 bits en su carpeta habitual. El compilador de C# ya forma parte de Windows y no hacen falta más paquetes.

```powershell
powershell -ExecutionPolicy Bypass -File app\package.ps1
```

Los cambios de cada versión están en el [registro de cambios](../CHANGELOG.md) (en inglés).

## Licencia

[MIT](../LICENSE) © 2026 Valas. Puedes usarlo, modificarlo y compartirlo libremente mientras se conserve el aviso de copyright.

El instalador incluye también [Node.js](../app/node-license.txt) y la fuente [Vazirmatn](https://github.com/rastikerdar/vazirmatn) de Saber Rastikerdar ([SIL OFL](../app/vazirmatn-license.txt)), cuya posición de línea se modificó para versiones antiguas de Safari. Los nombres y logotipos de productos pertenecen a sus propietarios; este proyecto no tiene relación con ellos.
