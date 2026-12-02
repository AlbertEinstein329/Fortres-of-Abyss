# Collider Fitter (Abyss Tools)

Reemplaza los **MeshCollider** de paredes, pilares y props por unos pocos colliders simples (cajas, cápsulas o esferas) que se ajustan a la forma. La física los calcula mucho más rápido que un MeshCollider de cientos o miles de triángulos.

Menú: **Tools → Abyss → Collider Fitter**.

## Uso

### En la escena (con Ctrl+Z)

1. Selecciona objetos en la Hierarchy. Si seleccionas un padre, entran todos sus hijos.
2. En la Scene view aparecen en **verde** los colliders que se van a crear. La ventana muestra cuántos MeshColliders hay ahora, cuántos colliders quedarán y el **ajuste promedio**.
3. Mueve los ajustes hasta que se vea bien y aprieta **Apply to selection**.
4. Si son instancias de un prefab, guarda el cambio con **Overrides → Apply**.

### En prefabs del Project (sin Ctrl+Z)

Selecciona los prefabs en la ventana Project y aprieta **Apply to prefabs**. Así todas las copias en todas las escenas reciben los colliders.

**Esto no se deshace con Ctrl+Z:** haz un commit antes. Los modelos `.fbx` no se pueden editar así; primero crea un prefab a partir de ellos.

## Ajustes

| Ajuste | Qué hace |
|---|---|
| Detail | Resolución: cubitos (vóxeles) a lo largo del lado más largo. Más = más fiel a la forma, más lento. |
| Max colliders | Máximo por malla. 1 = una caja que envuelve todo. |
| Merge tolerance | Junta dos cajas si la unión agrega menos de este porcentaje de aire. Más alto = menos colliders y más sueltos. |
| Min thickness | Grosor mínimo en metros. Las mallas planas (una pared de 2 triángulos) necesitan grosor para frenar al jugador. |
| Allow capsule / sphere | Usa una cápsula o una esfera cuando encaja mejor (pilares redondos, barriles). |
| Skip smaller than | No pone colliders a decoraciones chicas. |
| Remove MeshColliders | Borra el MeshCollider de cada malla procesada. |

Los colliders nuevos quedan en un hijo llamado `_GeneratedColliders`, con la misma capa, tag y flags estáticos del objeto. Si el MeshCollider tenía un material físico o era trigger, eso se conserva. **Remove generated** borra solo lo que creó la herramienta.

## Cómo funciona

1. Convierte la malla en cubitos (vóxeles) y rellena el interior si la malla es cerrada.
2. Arma cajas sobre los vóxeles sólidos y las va juntando, primero las que agregan menos aire, hasta llegar al máximo.
3. Encoge cada caja a la superficie real, salvo en las caras que tocan otra caja, para que no quede una rendija entre ellas.
4. Compara con una sola cápsula o esfera y se queda con lo que ajuste mejor con menos colliders.

## Pruebas con el pack de Toby Fredson

Se compararon 441 rayos por objeto contra el MeshCollider original:

| Objeto | Triángulos | Detail 16 / máx. 4 | Detail 32 / máx. 12 |
|---|---|---|---|
| Arco | 1.291 | 4 cajas, 27 % de aire extra | 12 cajas, 15 % |
| Pilar | 586 | 2 cajas, 27 % | 12 cajas, 15 % |
| Viga | 220 | 2 cajas, 21 % | 6 cajas, 11 % |
| Puerta | 1.185 | 2 cajas, 24 % | 12 cajas, 20 % |
| Pared plana | 2 | 1 caja, 14 % | 1 caja, 14 % |
| Torre | 152 | 4 cajas, 33 % | 12 cajas, 20 % |

En ninguna combinación pasó un rayo donde la malla original bloqueaba (**0 fugas**). El hueco del arco sigue abierto.

"Aire extra" son los rayos que chocan donde antes había aire: en bordes redondeados la caja tapa un poco más que la malla. Para paredes y pisos no se nota. Para piezas por donde el jugador pasa cerca (arcos, puertas), sube el **Detail** y el **Max colliders**.

## Límites

- Las cajas siguen los ejes **de la malla**, no los del mundo: una pared rotada funciona bien.
- Una pieza diagonal dentro de la malla (una viga en diagonal) necesita varias cajas en escalera.
- Las mallas con huesos (SkinnedMeshRenderer, personajes) se saltean.

## Pasarla al proyecto principal

Copia la carpeta `Assets/AbyssTools/ColliderFitter/` entera, con los `.meta`. Tiene su propio Assembly Definition solo para el editor y no depende de ningún script del juego.

Si después de copiarla no aparece el menú, haz clic derecho en la carpeta → **Reimport**.
