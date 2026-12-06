# Weapon Socket Adjuster (Abyss Tools)

Pone un arma de cualquier pack en la mano de un personaje, la ajusta mientras ves la animación y lo guarda en el prefab. Menú: **Tools → Abyss → Weapon Socket Adjuster**.

## Uso (de arriba hacia abajo en la ventana)

1. **Character:** arrastra el personaje **desde la Hierarchy** (una instancia en la escena, no el prefab del Project). Si está seleccionado, usa el botón **Use selected**.
2. **Bone:** si el rig es Humanoid, elige el hueso de la lista (RightHand, LeftHand, Chest...). Si no, arrastra el hueso a mano. Si el hueso tiene un hijo con "weapon" en el nombre (como `DEF-weapon-hand` en los goblins de Charttyp), aparece un botón para usarlo.
3. **Socket:** si el personaje ya tiene sockets, aparecen en **Existing sockets**: elige uno para volver a ajustarlo. Cuenta como socket cualquier objeto dentro del personaje con "socket" en el nombre.
   - Al abrir la ventana con un socket seleccionado en la Hierarchy, carga ese.
   - Al abrirla con el personaje seleccionado, carga el primer socket que encuentre.
   - **Create new socket** crea un objeto vacío dentro del hueso. Su escala compensa la del hueso, así que el arma mantiene su tamaño real aunque el rig venga en centímetros (el goblin tiene la mano a escala ×100).
4. **Weapons:** agrega a la lista todas las armas que debe sostener el socket (lanza, hacha, maza...). Con **◀ ▶** o con el botón de cada arma, cambias la que se muestra. Sirve para ver si un mismo agarre sirve para todas, o cuál necesita su propio preset.
   - Con **Preview only** activado, el arma solo se muestra para ajustar y nunca se guarda.
   - Desactivado, el arma pasa a ser parte del personaje.
5. **Animation pose:** elige un clip del Animator Controller (o cualquier clip) y muévete con el slider, **Play**, o frame a frame. Revisa el agarre en varios frames, sobre todo en el ataque.
6. **Ajuste:** mueve o rota el socket con los handles en la Scene view (**Move / Rotate**) o con los números:
   - **Offset from bone (m):** distancia real en metros, sin importar la escala del rig.
   - **Local rotation:** en grados.
   - **Turn 90°:** botones X / Y / Z (− y +) que giran el socket 90° sobre sus propios ejes. Las armas de los packs suelen venir acostadas o mirando hacia atrás.
   - **Snap to 15°** redondea la rotación, **Flip 180° (Y)** da vuelta el arma y **Align with bone** vuelve a los ejes del hueso.
7. **Save socket to prefab:** guarda el socket, y el arma si no es de vista previa, en el prefab del personaje. **Rest pose** devuelve el personaje a su pose normal.

## Presets de agarre

Un preset guarda **hueso, nombre del socket, desfase en metros y rotación** (y, si quieres, el arma) en un asset. Por ejemplo, "Spear_Grip" o "Bow_Grip".

- **Save as new...** crea el preset desde el socket actual.
- **Overwrite** actualiza el preset elegido con el socket actual.
- **Apply** pone ese agarre en el personaje actual: reutiliza el socket si existe, lo crea si no, y muestra el arma del preset.
- **Saved presets** lista todos los presets del proyecto.

El hueso se busca primero como hueso humanoide (por ejemplo, RightHand) y, si no, por nombre (por ejemplo, `DEF-weapon-hand`). El desfase y la rotación son relativos al hueso, así que el preset funciona igual en cualquier personaje con **el mismo rig**. Con un rig distinto, los ejes del hueso pueden apuntar a otro lado y el arma quedaría girada: en ese caso ajusta y guarda otro preset.

## Copiar el socket a otros personajes

En la sección **7**, selecciona los otros personajes y aprieta **Copy**. Pueden estar en la Hierarchy (instancias en la escena, se deshace con Ctrl+Z) o en el Project (prefabs, se guardan en disco sin Ctrl+Z, con una confirmación antes).

- Copia el socket con el mismo hueso, desfase y rotación.
- Con la opción marcada, copia también las armas pegadas al socket (no las de vista previa).
- Si el personaje ya tiene ese socket, lo actualiza: no crea otro ni duplica el arma.
- Se ignoran los objetos seleccionados que no tienen Animator (por ejemplo, prefabs de armas).

En la Scene view, el socket muestra sus ejes: rojo = X, verde = Y, azul = Z (la dirección hacia adelante del arma).

## Avisos que muestra

- **Escala del socket distinta de 1:** el arma se vería más grande o más chica. Botón **Fix scale**.
- **Pivote del arma lejos de su centro:** el modelo rota alrededor de la punta o de otro punto, no del mango. Arreglo: mete el modelo dentro de un objeto vacío y muévelo hasta que el mango quede en (0, 0, 0).

## Equipar por código en el juego

El socket ya tiene la posición y rotación correctas, así que el arma entra en (0, 0, 0):

```csharp
Instantiate(weaponPrefab, weaponSocket, false);
```

El `false` hace que el arma tome la posición local del socket en vez de quedarse donde estaba en el mundo.

## Pasarla al proyecto principal

Copia la carpeta `Assets/AbyssTools/WeaponSocketAdjuster/` entera, con los `.meta`. Tiene su propio Assembly Definition solo para el editor y no depende de ningún script del juego.
