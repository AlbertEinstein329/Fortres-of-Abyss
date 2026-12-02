# Weapon Socket Adjuster (Abyss Tools)

Pone un arma de cualquier pack en la mano de un personaje, la ajusta mientras ves la animación y lo guarda en el prefab. Menú: **Tools → Abyss → Weapon Socket Adjuster**.

## Uso (de arriba hacia abajo en la ventana)

1. **Character:** arrastra el personaje **desde la Hierarchy** (una instancia en la escena, no el prefab del Project). Si está seleccionado, usa el botón **Use selected**.
2. **Bone:** si el rig es Humanoid, elige el hueso de la lista (RightHand, LeftHand, Chest...). Si no, arrastra el hueso a mano. Si el hueso tiene un hijo con "weapon" en el nombre (como `DEF-weapon-hand` en los goblins de Charttyp), aparece un botón para usarlo.
3. **Socket:** **Create socket** crea un objeto vacío dentro del hueso. Su escala compensa la del hueso, así que el arma mantiene su tamaño real aunque el rig venga en centímetros (el goblin tiene la mano a escala ×100).
4. **Weapon:** arrastra el prefab del arma.
   - Con **Preview only** activado, el arma solo se muestra para ajustar y nunca se guarda.
   - Desactivado, el arma pasa a ser parte del personaje.
5. **Animation pose:** elige un clip del Animator Controller (o cualquier clip) y muévete con el slider, **Play**, o frame a frame. Revisa el agarre en varios frames, sobre todo en el ataque.
6. **Ajuste:** mueve o rota el socket con los handles en la Scene view (**Move / Rotate**) o con los números:
   - **Offset from bone (m):** distancia real en metros, sin importar la escala del rig.
   - **Local rotation:** en grados.
7. **Save socket to prefab:** guarda el socket, y el arma si no es de vista previa, en el prefab del personaje. **Rest pose** devuelve el personaje a su pose normal.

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
