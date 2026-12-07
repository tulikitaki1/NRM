# NRM - Navi Rueda Mod (Dedicado para sol :3)

Mod para **Celeste (Everest + CelesteNet)** que lleva la rueda de emotes de CelesteNet al teclado con soporte completo de personalización, pestañas, organizador en caliente, creación de emotes de texto con paleta de 16 colores sincronizada entre usuarios NRM, copia silenciosa de emotes y actualización automática desde GitHub (`tulikitaki1/NRM`).

## Novedades recientes

### v1.7.1
- **Fix de color encima del personaje**: corregido el renderizado en vivo de los emotes de texto con color sobre tu nombre y el de otros usuarios con NRM mediante parche IL directo (`ILHook`) sobre `GhostEmote.Render`.

### v1.7.0

- **Creador de emotes de texto en caliente**: dentro de *Mod Options -> Editar emotes y pestañas*, pulsa **+ Texto** en la barra superior para escribir tu propio emote (como `LMAO`, `ALMOST`, `GG`, etc.), elegir su color y decidir en qué pestaña y ranura añadirlo (o crear una pestaña nueva sobre la marcha).
- **Paleta de 16 colores sincronizada entre usuarios NRM**:
  - Pulsa `C` (o usa la barra de herramientas) sobre cualquier emote de texto en el editor para cambiarle el color.
  - Todo jugador que tenga **NRM** verá ese emote sobre tu personaje en el color exacto que elegiste (paquete P2P `NRM/EmoteColor` junto al envío normal `DataEmote`).
  - Los jugadores **sin NRM** siguen viendo el texto limpio en blanco sin etiquetas raras (`GhostEmote.Render` / `PixelFontSize.Draw` de CelesteNet no interpretan etiquetas de color en el chat flotante).
- **Actualizaciones automáticas siempre activas**: se eliminó el interruptor On/Off de GitHub para que todos reciban mejoras automáticamente; se conserva el botón de 1 clic (*Buscar y actualizar NRM*) y auto-actualización en el siguiente arranque si no se pulsó antes.

## Funciones principales

- **Rueda de emotes en teclado**: mantén `W` o `Shift` (o modo *Presionar tecla*) para abrir la rueda, selecciona con **Flechas**, **WASD** o teclas **Personalizadas** y suelta para enviar.
- **Casillas por pestaña (`8 / 12 / 16`)**: configurable desde *Mod Options*; en `12` o `16` casillas, usa Izquierda/Derecha para girar paso a paso y Arriba/Abajo para saltos rápidos. Pulsa o mantén `F` (personalizable) para enviar o hacer auto-spam del emote seleccionado sin cerrar la rueda.
- **Rainbow de todos los emotes**: asigna una tecla opcional en *Mod Options* -> *Config. Teclado* para enviar en cadena todos tus emotes en orden sin alterar la rueda (vuelve a pulsarla para detenerlo).
- **Modo Congelar personaje**: opción en *Mod Options* para congelar al personaje en su sitio al abrir la rueda (como abrir el chat con `T`) mientras los emotes siguen animándose en vivo.
- **Editor de rueda y pestañas en caliente** (*Mod Options -> Editar emotes y pestañas*): añade o quita emotes del catálogo, crea o edita emotes de texto con color, añade o elimina pestañas, vacía una pestaña completa y mueve/intercambia emotes en vivo sin reiniciar; todo se guarda en `emotes.txt` y en `Saves/modsettings-NRM.celeste`.
- **Copiar emotes en silencio (`/pr <jugador>`)**:
  - Escribe `/pr <nombre>` (o `/nr` / `/nrm`) en el chat de CelesteNet, o usa *Mod Options -> Copiar emotes de jugador*.
  - El comando es interceptado localmente y **nunca** se envía al chat público ni lo ven otros jugadores; pide la lista de emotes por paquetes P2P silenciosos (`NRM/Hello`, `NRM/EmoteReq`, `NRM/EmoteList`), añade los que te falten y los guarda automáticamente.
- **Catálogo completo de emotes**: incluye 125+ retratos, iconos GUI y sprites icónicos de Celeste (Madeline, Badeline, Theo, Granny, Oshiro, Mom, selfies, corazones, fresas doradas/luna, gemas de la cima, pájaro, Kevin, medusa, pez globo, etc.) listos para usar desde la rueda.
- **Actualizador automático desde GitHub**: al iniciar Celeste, Everest comprueba `https://github.com/tulikitaki1/NRM/releases/latest/download/update.yaml` (y NRM incluye respaldo automático en pantalla de inicio + botón directo en *Mod Options*).
