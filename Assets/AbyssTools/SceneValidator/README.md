# Scene Validator (Abyss Tools)

Herramienta de editor que revisa la escena abierta y lista los problemas. Menú: **Tools → Abyss → Scene Validator** → **Run**.

- **Clic** en un problema: selecciona el objeto (o mueve la cámara al punto).
- **Doble clic**: centra la vista en él.
- Los problemas con posición (caídas) se marcan en la Scene view con un círculo y una línea.
- Los botones de error, aviso e info filtran la lista. **Rules** activa o desactiva cada regla.

## Pasarla al proyecto principal

Copia la carpeta `Assets/AbyssTools/SceneValidator/` completa, con los `.meta`. No depende de ningún script del juego:

- Tiene su propio Assembly Definition, solo para el editor, así que no entra en la build.
- Las reglas que miran tus scripts (`PlayerRespawn`, etc.) los buscan **por nombre**. Si un nombre cambia, la herramienta avisa; no se rompe la compilación.

## Ajustes

En la ventana, **Create** guarda un `SceneValidatorSettings.asset`. Ahí se configura:

| Campo | Para qué |
|---|---|
| `ownScriptFolders` | Carpetas con TUS scripts. Solo en esos scripts se avisa de los fields vacíos (None). |
| `optionalFields` | Fields que pueden quedar vacíos, como `Tipo.field` (ej. `BowWeapon.animator`). |
| `requiredFields` | Fields que nunca pueden estar vacíos (ej. `PlayerRespawn.defaultCheckpoint`). |
| `componentCounts` | Cuántos de cada componente debe haber (ej. exactamente 1 `AudioListener`). |
| `reachableFromTypes` | Desde dónde se considera alcanzable el NavMesh para buscar caídas (ignora techos). |
| `probeDistance` | Tiene que ser mayor que el radio del agente del NavMesh. |
| `maxSafeDrop` | Caída máxima en metros antes de avisar. |

## Reglas incluidas

| Regla | Detecta |
|---|---|
| Missing scripts | Componentes cuyo script fue borrado o renombrado. |
| Broken references | Fields en "Missing" (apuntaban a algo que se borró). |
| Empty references (own scripts) | Fields en None en tus scripts. |
| Required fields | Fields obligatorios vacíos. |
| Component counts | Falta o sobra un componente (`AudioListener`, `EventSystem`, `PlayerRespawn`...). |
| Missing prefabs | Instancias cuyo prefab ya no existe. |
| Materials | Slots sin material, shaders rotos (rosa) y shaders Built-in en un proyecto URP. |
| NavMesh agents | Enemigos fuera del NavMesh, o NavMesh sin bakear. |
| Fall holes | Bordes del NavMesh sin pared ni suelo debajo (vacío) o con una caída muy alta. Agrupa los puntos en tramos. |

**Límite de Fall holes:** solo revisa por donde llega el NavMesh. Si el jugador puede saltar a un lugar que el NavMesh no cubre, ese lugar no se revisa.

## Agregar una regla nueva

Crea una clase en `Editor/Rules/` que implemente `IValidationRule`. La ventana la encuentra sola:

```csharp
namespace AbyssTools.SceneValidator.Rules
{
    public sealed class MyRule : IValidationRule
    {
        public string Name => "My rule";
        public string Description => "What it checks.";

        public void Run(ValidationContext context)
        {
            foreach (UnityEngine.Light light in context.Components<UnityEngine.Light>(onlyActive: true))
            {
                if (light.range > 50f)
                    context.Report(Severity.Warning, $"{ValidationContext.PathOf(light)} has a huge range.", light);
            }
        }
    }
}
```
