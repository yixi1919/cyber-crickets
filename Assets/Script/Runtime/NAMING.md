# Runtime naming conventions

- Classes, enums, public methods, properties, events and enum members use `PascalCase`.
- Private fields and parameters use `camelCase`.
- Boolean names begin with `is`, `has`, `can` or an equivalent predicate.
- Acronyms use normal casing: `Ui`, `Id`, `Sfx`; avoid all-capital abbreviations such as `UM` or `BGMVolum`.
- Unity-facing renamed serialized fields carry `FormerlySerializedAs` until all existing assets have been resaved.
- New scripts belong in a `Runtime/<domain>` folder; do not add business scripts directly under `Assets/Script`.
