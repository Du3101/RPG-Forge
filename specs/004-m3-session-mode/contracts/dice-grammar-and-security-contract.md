# Contract: Gramática Segura e Limites do Interpretador de Dados (Marco M3)

**Feature**: `004-m3-session-mode` | **Layer**: `RpgForge.Domain.Dice` (100% C# puro, sem `eval` nem código dinâmico)

---

## 1. Gramática Formal (EBNF)

```ebnf
Input         := WS Expression (WS+ TrailingLabel)? WS EOF
Expression    := Term (WS ('+' | '-') WS Term)*
Term          := Unary (WS ('*' | '/') WS Unary)*
Unary         := ('+' | '-') WS Unary | Primary
Primary       := '(' WS Expression WS ')' | DiceTerm | Integer
DiceTerm      := (Integer)? ('d' | 'D') (Integer | '%') (KeepDrop)?
KeepDrop      := ('kh' | 'kl' | 'dh' | 'dl') (Integer)?   ; case-insensitive
Integer       := [0-9]+
TrailingLabel := [Letter | '#'] [^control]*                ; não pode começar por operador nem por 'd'(digit|'%')
WS            := [ \t]*
```

- Quando `Integer` antes de `d`/`D` é omitido, assume-se `1` (ex.: `d20` = `1d20`, `d%` = `1d100`).
- Quando `Integer` após `kh`/`kl`/`dh`/`dl` é omitido, assume-se `1` (ex.: `2d20kh` = `2d20kh1`).
- `%` como face equivale estritamente a `100` (`d%` = `1d100`, `2d%` = `2d100`).

---

## 2. Regras de Desambiguação de Lexing (`TrailingLabel`)

| Entrada | Resultado | Observação |
|---|---|---|
| `1d20 + 5 Percepção` | Válido | Expressão `1d20 + 5`, rótulo `"Percepção"`. |
| `2d20kh1 + 3 Investigação oculta` | Válido | Expressão `2d20kh1 + 3`, rótulo `"Investigação oculta"`. |
| `(2d6 + 4) / 2 Metade` | Válido | Expressão `(2d6 + 4) / 2`, rótulo `"Metade"`. |
| `1d20 Dano` | Válido | Expressão `1d20`, rótulo `"Dano"` (`D` seguido de `a`, não dígito/`%`). |
| `1d20 #ataque-1` | Válido | Expressão `1d20`, rótulo `"#ataque-1"`. |
| `1d20 + Dano` | Inválido (`DiceSyntaxInvalid`) | Operador `+` sem operando direito. |
| `1d20 5` | Inválido (`DiceSyntaxInvalid`) | Rótulo não pode iniciar por dígito. |
| `1d20 d6` | Inválido (`DiceSyntaxInvalid`) | Segundo grupo sem operador entre eles. |
| `1d20; rm -rf` | Inválido (`DiceSyntaxInvalid`) | Caractere `;` proibido. |
| `eval(1+1)` | Inválido (`DiceSyntaxInvalid`) | Identificador arbitrário proibido. |
| `1d20kh1 + 2d6` | Válido | Expressão completa sem rótulo. |

---

## 3. Precedência e Arredondamento (`floor`)

1. Parênteses `(...)`
2. Unário `+` / `-`
3. Multiplicação `*` e Divisão `/` (associativas à esquerda)
4. Adição `+` e Subtração `-` (associativas à esquerda)

**Divisão inteira (`floor`):**
- Arredonda sempre para baixo (em direção a −∞):
  - `5 / 2 = 2`
  - `7 / 2 = 3`
  - `-5 / 2 = -3`
  - `(-2d6) / 2` quando `-5 / 2 = -3`
- Divisor `0` (direto como `10 / 0` ou dinâmico como `1d20 / (2 - 2)`): sempre retorna `ErrorCode.DiceDivisionByZero`.
- Overflow em aritmética `checked` (`long`): retorna `ErrorCode.DiceNumericOverflow`.

---

## 4. Seleção `kh` / `kl` / `dh` / `dl`

- `kh` / `kl`: exige `1 <= k <= N` (onde `N` é `DiceCount`).
- `dh` / `dl`: exige `1 <= k < N` (ao menos `1` dado deve permanecer).
- **Desempate determinístico:** ao ordenar para selecionar mantidos/descartados, `kh`/`dh` ordena por `(Value DESC, Index ASC)` e `kl`/`dl` ordena por `(Value ASC, Index ASC)`.
- `Rolls` preserva a ordem original de rolagem (`Index = 0..N-1`) com `IsKept`, `IsNaturalMin` (`Value == 1`) e `IsNaturalMax` (`Value == Faces`).

---

## 5. Limites de Segurança e `ErrorCode`s

| Condição | Limite | `ErrorCode` |
|---|---|---|
| Entrada vazia / apenas espaços | `len >= 1` | `DiceExpressionEmpty` |
| Expressão longa demais | `<= 256` chars | `DiceExpressionTooLong` |
| Profundidade de parênteses | `<= 16` níveis | `DiceParenthesisDepthExceeded` |
| Quantidade de dados no grupo | `1..100` | `DiceCountOutOfRange` |
| Número de faces no grupo | `2..1000` | `DiceFacesOutOfRange` |
| Total de dados somados na expressão | `<= 200` | `DiceTotalCountExceeded` |
| Seleção `kh`/`kl`/`dh`/`dl` inválida | `kh/kl: 1..N`, `dh/dl: 1..N-1` | `DiceSelectionInvalid` |
| Rótulo acima do limite ou com controle | `<= 80` chars | `DiceLabelTooLong` |
| Divisão por zero | `divisor != 0` | `DiceDivisionByZero` |
| Estouro numérico | `checked long` | `DiceNumericOverflow` |
| Qualquer sintaxe/token inválido | EBNF | `DiceSyntaxInvalid` |

---

## 6. Atalhos Rápidos da Interface

- Dados comuns: `d4`, `d6`, `d8`, `d10`, `d12`, `d20`, `d100`.
- **Vantagem:** dispara imediatamente `2d20kh1` (ou `2d20kh1 <rótulo>` se houver rótulo no campo opcional).
- **Desvantagem:** dispara imediatamente `2d20kl1` (ou `2d20kl1 <rótulo>`).
