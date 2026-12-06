# Animation Tools (Abyss Tools)

Dos herramientas para las animaciones de los brazos y de los enemigos:

- **Tools → Abyss → Arms Animator Builder:** arma el Animator Controller de los brazos a partir de las carpetas de clips.
- **Tools → Abyss → Animation Event Editor:** marca el frame de golpe en cada clip y calcula el `windupTime` de los enemigos.

---

## Arms Animator Builder

### Uso

1. Abre la ventana. La primera vez propone las carpetas `Animation/Player/SwordShield` (WeaponType 1) y `Animation/Player/Bow` (WeaponType 4).
2. En cada arma, revisa la tabla: una fila por subcarpeta de `Actions/` y `Skills/`, con su **rol** y su **parámetro**, ambos deducidos del nombre de la carpeta. Puedes cambiarlos.
3. Aprieta **Build Animator Controller**.

Por defecto genera `Animation/Player/PlayerArms_Generated.controller` y **no toca** `PlayerArms.controller`. Si generas sobre un controller que ya existe, se vacía y se vuelve a armar en el mismo archivo, así que los prefabs que lo usan siguen apuntando a él. Los cambios hechos a mano dentro de ese controller se pierden.

### Roles

| Rol | Qué arma | Parámetro |
|---|---|---|
| Idle | Estado de reposo del arma (por defecto). | — |
| Locomotion | Caminar y correr, mezclados en el Idle (0 = quieto, 0,5 = caminando, 1 = corriendo). | float `MoveSpeed` |
| OneShot | Un trigger reproduce el clip una vez y vuelve a Idle. Si la carpeta tiene fases (Draw, Charge, Raise, Dodge, Fall, Aim, Hold, Activate, Shove, Release, Hit), las encadena en ese orden. Si no, usa el clip principal (`_01`, Forward o Front). | trigger |
| Hold | Mientras el bool está activo: entrada → bucle; al apagarse, salida → Idle. Un clip `_Hit` se reproduce con el trigger `<bool>Hit`. | bool |
| Charge | Tensado del arco: el bool empieza a tensar, `DrawRatio` (0 a 1) mueve el clip al ritmo del tensado real, en 1 pasa al bucle de apuntar, y `Release` dispara. | bool + `DrawRatio` + `Release` |
| Equip | Se reproduce al cambiar a esta arma (`WeaponType`). | — |
| Ignore | No se usa (por ejemplo, AimHold y Release, que ya los usa Draw). | — |

Los clips que no entran en la cadena (variantes como `Light_02` o `Spin_02`) igual se crean como estados **sueltos**, para conectarlos a mano si hacen falta.

### Parámetros y el código actual

| Parámetro | ¿Lo mueve ya el código? |
|---|---|
| `WeaponType`, `AttackSpeed`, `Attack`, `SpinAttack`, `Drawing`, `DrawRatio`, `Release` | **Sí**, con los mismos nombres que el `PlayerArms.controller` actual. |
| `HeavyAttack`, `Blocking`, `BlockingHit`, `Hit`, `Jump`, `Dash`, `Airborne`, `MoveSpeed`, `Skill02`… `Skill21` | **No todavía.** Hasta que el código los mueva, esos estados no se activan (no rompen nada). |

Para usar el pesado con su propia animación, cambia el **Animator Trigger** de esa acción a `HeavyAttack` en el Inspector del arma. Es un dato del Inspector, no código.

**Avatar Mask de solo brazos** (`Animation/Player/ArmsOnly.mask`): con esta opción, la columna, la cadera y las piernas no se mueven. Así un corte de Mixamo que gira el torso no saca los brazos de la cámara.

---

## Animation Event Editor

### Uso

1. **Preview character** (opcional): un personaje en la escena (FPArms o un goblin) para ver la pose mientras recorres el clip.
2. **Clip:** elige un clip, o uno del Animator del personaje. **◀ Prev / Next ▶** recorre los clips de la misma carpeta.
3. **Timeline:** haz clic o arrastra para moverte; también **< Frame / Frame >** y **Play**.
   - En verde, los eventos de golpe (`ActionHit` o `Strike`).
   - En rojo, el de fin (`ActionEnd`).
   - En amarillo, el resto.
4. **Add at playhead:** agrega `ActionHit`, `ActionEnd` o `Strike` en el frame actual, o una función propia. **Add ActionEnd at 95%** pone el de fin cerca del final.
5. Cada evento tiene **Go** (ir a él), **Here** (moverlo al frame actual) y **X** (borrarlo).
6. **Save** escribe los eventos; **Revert** descarta los cambios.

Funciona con archivos `.anim` y con clips dentro de un FBX. En el FBX, los eventos se guardan en los ajustes de importación, que es donde Unity los conserva al reimportar.

### Escribir el `windupTime`

1. **Target:** el asset `EnemyData` del enemigo. **Field:** `windupTime`.
2. El clip debe tener un evento `AnimEvent_Strike` en el frame del golpe.
3. **Animator state speed:** la velocidad del estado de ataque en el Animator (1 = normal). **Extra delay:** tiempo antes de que el clip empiece de verdad, por ejemplo la transición de entrada.
4. **Write** guarda `windupTime = tiempo del golpe ÷ velocidad + demora`, y se puede deshacer con Ctrl+Z.

### Revisar una carpeta

Elige una carpeta, los eventos obligatorios (por defecto `AnimEvent_ActionHit, AnimEvent_ActionEnd`) y un filtro (por defecto, solo rutas con "Attack" o "Skill": los idles no necesitan golpe). **Check** lista los clips a los que les falta algo; con un clic en el nombre se abre ese clip.

---

## Pasarla al proyecto principal

Copia la carpeta `Assets/AbyssTools/AnimationTools/` entera, con los `.meta`. Tiene su propio Assembly Definition solo para el editor y no depende de ningún script del juego: los nombres de parámetros y eventos están escritos como texto (en `ArmsParams` y en los botones del editor de eventos).

Si después de copiarla no aparecen los menús, haz clic derecho en la carpeta → **Reimport**.
