# Edge Snap (Abyss Tools)

Hace que las piezas de un escenario (pisos, paredes, cubos) se peguen por sus caras al acercarlas, sin quedar separadas ni solaparse.

## Uso

1. Elige la herramienta **Move** (W).
2. Arrastra una pieza hacia otra. Cuando una cara queda a menos de la **distancia** configurada (0,3 m por defecto), se pega.
   - Mientras está pegada, la pieza que mueves se marca en **amarillo** y la vecina en **cian**.
   - Para despegarla, sigue arrastrando más allá de la distancia.
3. Solo se pega en los ejes por los que estás arrastrando: si mueves por X, la pieza no salta en Y.

Con **Align edges** activado, además alinea los bordes de piezas que quedan lado a lado (dos baldosas en fila quedan al ras, no corridas unos centímetros).

### Panel en la Scene view

Aparece como **Edge Snap**. Si no lo ves, en la Scene view presiona `` ` `` (o el menú ⋮ → **Overlays**) y actívalo.

| Opción | Para qué |
|---|---|
| Enabled | Activa o desactiva el snap al arrastrar. |
| Distance (m) | A qué distancia se pegan las caras. |
| Align edges | También alinea bordes de piezas vecinas. |
| Use colliders | Usa la forma del collider en vez de la malla visible. Mejor para paredes de roca con bordes irregulares. |
| Snap selection now | Arregla piezas ya colocadas: cierra huecos y solapes chicos alrededor de la selección. Atajo: **Ctrl+Shift+E**. |

También está en el menú **Tools → Abyss → Edge Snap**.

## Límites

- Trabaja con las **cajas** de las piezas (sus bounds), alineadas a los ejes del mundo. Es exacto con piezas rotadas de a 90°, que es como se arman los kits modulares. Con una pieza rotada 45°, la caja es más grande que la pieza y quedará un hueco.
- Si la malla tiene salientes (rocas que sobresalen), la caja las incluye y las piezas se pegan por los salientes. En ese caso activa **Use colliders**, si las piezas tienen un collider simple.
- La configuración se guarda por usuario (EditorPrefs), no en el proyecto.

## Pasarla al proyecto principal

Copia la carpeta `Assets/AbyssTools/EdgeSnap/` entera, con los `.meta`. Tiene su propio Assembly Definition solo para el editor y no depende de ningún script del juego.
