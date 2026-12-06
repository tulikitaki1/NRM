# NRM - Navi Rueda Mod (Dedicado para sol :3)

Mod para **Celeste (Everest + CelesteNet)** que lleva la rueda de emotes de CelesteNet al teclado con soporte completo de personalización, pestañas, organizador en caliente, copia silenciosa de emotes desde otros usuarios de NRM y actualización automática desde GitHub (`tulikitaki1/NRM`).

## Funciones principales

- **Rueda de emotes en teclado**: mantén `W` o `Shift` (o modo *Presionar tecla*) para abrir la rueda, selecciona con **Flechas**, **WASD** o teclas **Personalizadas** y suelta para enviar.
- **Casillas por pestaña (`8 / 12 / 16`)**: configurable desde *Mod Options*; en `12` o `16` casillas, usa Izquierda/Derecha para girar paso a paso y Arriba/Abajo para saltos rápidos. Pulsa o mantén `F` (personalizable) para enviar o hacer auto-spam del emote seleccionado sin cerrar la rueda.
- **Rainbow de todos los emotes**: asigna una tecla opcional en *Mod Options* -> *Config. Teclado* para enviar en cadena todos tus emotes en orden sin alterar la rueda (vuelve a pulsarla para detenerlo).
- **Modo Congelar personaje**: opción en *Mod Options* para congelar al personaje en su sitio al abrir la rueda (como abrir el chat con `T`) mientras los emotes siguen animándose en vivo.
- **Organizar emotes en caliente** (*Mod Options -> Organizar emotes de la rueda*): mueve cualquier emote de posición o de pestaña en vivo sin reiniciar; todo se guarda en `emotes.txt` y en `Saves/modsettings-NRM.celeste`.
- **Copiar emotes en silencio (`/pr <jugador>`)**:
  - Escribe `/pr <nombre>` (o `/nr` / `/nrm`) en el chat de CelesteNet, o usa *Mod Options -> Copiar emotes de jugador*.
  - El comando es interceptado localmente y **nunca** se envía al chat público ni lo ven otros jugadores; pide la lista de emotes por paquetes P2P silenciosos (`NRM/Hello`, `NRM/EmoteReq`, `NRM/EmoteList`), añade los que te falten y los guarda automáticamente.
- **Catálogo completo de emotes**: incluye 125+ retratos, iconos GUI y sprites icónicos de Celeste (Madeline, Badeline, Theo, Granny, Oshiro, Mom, selfies, corazones, fresas doradas/luna, gemas de la cima, pájaro, Kevin, medusa, pez globo, etc.) listos para usar desde la rueda.
- **Actualizador automático desde GitHub**: al iniciar Celeste, Everest comprueba `https://github.com/tulikitaki1/NRM/releases/latest/download/update.yaml`.

## Cómo subir a GitHub (`tulikitaki1`) y activar auto-actualizaciones

1. El repositorio oficial es **`https://github.com/tulikitaki1/NRM`**.
2. Sube el contenido de esta carpeta `Mods/NRM/` al repositorio:
   ```powershell
   git add .
   git commit -m "Release v1.5.0"
   git push -u origin main
   ```
3. Ejecuta el generador de release (si aún no generaste los archivos):
   ```powershell
   powershell -ExecutionPolicy Bypass -File .\tools\Build-Release.ps1
   ```
   Esto genera en la carpeta padre de `Mods` (`...\Celeste\NRM_GitHub_Release\`) los dos archivos listos:
   - `NRM.zip`
   - `update.yaml`
4. En GitHub (`tulikitaki1/NRM`), entra a **Releases -> Draft a new release** (o usa `gh release create`):
   - **Tag**: `v1.5.0` (debe coincidir exactamente con `Version` en `everest.yaml` y la URL en `update.yaml`).
   - **Adjunta los dos archivos** (`NRM.zip` y `update.yaml`) desde `NRM_GitHub_Release/`.
   - Pulsa **Publish release** (marcado como *Latest*).
5. En futuras actualizaciones: sube `Version:` en `everest.yaml` (ej. `1.6.0`), ejecuta `.\tools\Build-Release.ps1` y crea el Release `v1.6.0` adjuntando los nuevos `NRM.zip` y `update.yaml`. Everest detectará y actualizará NRM automáticamente al lanzar Celeste.
