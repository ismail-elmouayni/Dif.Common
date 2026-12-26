# Dif.Common.TextResolution

Finds the terms of a vocabulary in free text, in any language, with typo tolerance. No dependency, no configuration, no domain knowledge.

```csharp
var colors = new TermResolver(
    [
        new("Black", ["noir", "nera", "schwarz", "black"]),
        new("Navy", ["bleu marine", "navy"]),
        new("Gold", ["doré", "gold"], NotNear: ["chain", "hardware"]),
    ],
    new TermResolverOptions(ReservedWords: ["Marlon"]));

colors.Find("Borsa NERA in pelle"); // Black
```

- Whole words only; the longest term wins.
- One error from 6 letters, two from 9 (configurable). Swapped neighbours count as one error.
- `NotNear` ignores a mention next to words that describe something else.
- `ReservedWords` are never read as a misspelled term.
- Positions refer to `TextNormalizer.Fold(text)`.
