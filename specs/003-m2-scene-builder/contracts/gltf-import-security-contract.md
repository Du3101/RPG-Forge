# Contract: Validação de Segurança e Pipeline de Importação `glTF 2.0` (Marco M2)

**Feature**: `003-m2-scene-builder` | **Date**: `2027-01-01` | **Spec**: [spec.md](../spec.md)

Este contrato rege a validação pré-instanciação, a cópia isolada no projeto local e o fallback seguro para modelos externos `.glb` e `.gltf`, cumprindo o Princípio VI da Constituição (`NFR-006`, `FR-018`–`FR-021`).

---

## 1. Limites Obrigatórios de Segurança

| Regra | Limite | Código em caso de violação |
| :--- | :--- | :--- |
| Extensão permitida | `.glb` (preferencial) ou `.gltf` (case-insensitive) | `ErrorCode.ImportExtensionUnsupported` |
| Tamanho total | `<= 26_214_400` bytes (`25 MB`), somando o arquivo principal e todos os recursos externos referenciados (`.bin`/texturas) | `ErrorCode.ImportFileTooLarge` |
| Contagem de triângulos | `<= 50_000` triângulos (soma de todas as primitivas de malha) | `ErrorCode.ImportTriangleLimitExceeded` |
| Contagem de texturas/imagens | `<= 16` entradas em `images[]` **e** `<= 16` entradas em `textures[]` | `ErrorCode.ImportTextureLimitExceeded` |
| Dimensão por textura | `width <= 2048` e `height <= 2048` pixels (lido do cabeçalho binário real) | `ErrorCode.ImportTextureResolutionExceeded` |
| Integridade estrutural | `asset.version` `2.x`; GLB `magic = 0x46546C67`, `version = 2`, `length` exato, chunks consistentes | `ErrorCode.ImportModelCorrupted` |
| Segurança de URIs | Apenas `data:` compatíveis ou caminhos relativos dentro da pasta de origem | `ErrorCode.ImportUnsafePathReference` |
| Recursos externos | Todos os arquivos relativos referenciados em `.gltf` devem existir no disco | `ErrorCode.ImportExternalResourceMissing` |

---

## 2. Pipeline de Validação (`GltfSecurityValidator` — C# puro)

Nenhuma chamada ao `GLTFDocument` do Godot ou cópia para a pasta do projeto ocorre antes de todas as etapas abaixo retornarem `Success`:

1. **Verificação de caminho e extensão:** confirma arquivo existente, legível e extensão `.glb` ou `.gltf`.
2. **Checagem inicial de tamanho:** rejeita imediatamente se o arquivo principal ultrapassar `26_214_400` bytes.
3. **Extração do JSON glTF e chunk BIN (quando `.glb`):**
   - Para `.glb`: valida cabeçalho de 12 bytes (`magic = 0x46546C67`, `version = 2`, `totalLength == fileLength`), lê o primeiro chunk obrigatório tipo `JSON` (`0x4E4F534A`), valida chunks subsequentes (`BIN = 0x004E4942`) sem ultrapassar `totalLength`.
   - Para `.gltf`: lê UTF-8 e faz parse JSON estrito (`Disallow` comentários/vírgulas extras).
4. **Versão `glTF 2.0`:** verifica `asset.version` começando com `"2."` (`2.0`).
5. **Sanitização de URIs (`buffers[].uri` e `images[].uri`):**
   - Rejeita `http://`, `https://`, `file://`, `ftp://` e qualquer esquema diferente de `data:`.
   - Rejeita caminhos absolutos (`/` ou `\`), prefixos de drive Windows (`C:`), UNC (`\\`), escapes `..` (incluindo decodificação percentual `%2e%2e`, `%2f`, `%5c`) e caracteres nulos.
   - Para `data:` URIs: decodifica em memória respeitando os limites de bytes totais (`25 MB`) e extrai MIME (`application/octet-stream`, `image/png`, `image/jpeg`, `image/webp`).
   - Para URIs relativas: normaliza e verifica contenção estrita dentro da pasta do arquivo `.gltf` (incluindo subpastas relativas seguras como `textures/albedo.png` via `SafePathValidator`); confirma existência e soma o tamanho ao total acumulado (`<= 25 MB`).
6. **Contagem de triângulos (`meshes[].primitives[]`):**
   - Para cada primitiva de malha: determina o modo (`4` = `TRIANGLES` padrão, `5` = `TRIANGLE_STRIP`, `6` = `TRIANGLE_FAN`; modos de ponto/linha somam `0`).
   - Obtém a contagem de vértices via `indices` accessor (`count`) ou via atributo `POSITION` accessor (`count`).
   - Calcula: `TRIANGLES => count / 3`; `TRIANGLE_STRIP` / `TRIANGLE_FAN => count >= 3 ? count - 2 : 0`.
   - Rejeita se a soma total exceder `50_000` ou se índices de accessor forem inválidos/fora de faixa.
7. **Contagem e resolução real de imagens e texturas (`images[]` e `textures[]`):**
   - Rejeita se `images.Count > 16` ou `textures.Count > 16`.
   - Para cada imagem (em `data:` URI, `bufferView` apontando para chunk `BIN` do `.glb` ou para `.bin` externo relativo validado de `.gltf`, ou arquivo de imagem relativo em pasta/subpasta segura), lê os bytes do cabeçalho real sem decodificar toda a imagem:
     - **PNG:** assinatura de 8 bytes + chunk `IHDR` (`width`, `height` big-endian uint32).
     - **JPEG:** scan de marcadores `SOF0`–`SOF3`, `SOF5`–`SOF7`, `SOF9`–`SOF11`, `SOF13`–`SOF15` (`height`, `width` big-endian uint16).
     - **WebP:** assinatura `RIFF....WEBP` + `VP8 ` (keyframe), `VP8L` (bitstream) ou `VP8X` (canvas 24-bit).
   - Rejeita se não for formato suportado válido ou se `width <= 0`, `height <= 0`, `width > 2048` ou `height > 2048`.

---

## 3. Cópia Isolada e Rollback

- Pasta de destino por modelo: `<projectDirectory>/imports/models/<importId:D>/`.
- Nome do arquivo principal sanitizado preservando extensão (ex.: `barrel.glb` ou `scene.gltf`); recursos auxiliares `.gltf` preservam sua subestrutura relativa validada dentro da pasta do modelo.
- **Atomicidade e rollback:** os arquivos são copiados para `<projectDirectory>/imports/models/.tmp-<importId:D>/` e movidos para `<importId:D>/` somente após cópia integral bem-sucedida; qualquer erro de I/O remove o diretório temporário sem deixar resíduos e sem alterar `imports/index.json`.
- Em caso de colisão de nome no projeto, o nome exibido recebe sufixo determinístico legível (`(Importado)`, `(Importado 2)`, ... até 80 chars) com `Guid` independente.

---

## 4. Instanciação, Alinhamento e Acabamento Visual

- **`AlignPivotToGround = true` (padrão):** calcula a `Aabb` combinada de todas as `MeshInstance3D` filhas da cena carregada e aplica offset local `(-center.X, -min.Y, -center.Z)` para apoiar a base exatamente em `y = 0`.
- **`InitialScale`:** aplicado uniformemente (`0.1f..10.0f`, padrão `1.0f`).
- **`FinishMode`:**
  - `KeepOriginal`: preserva materiais `glTF` originais.
  - `ApplyPsxModernized`: converte materiais para `ShaderMaterial` com `psx_surface.gdshader`, preservando `albedo_texture` com `filter_nearest` e `albedo_color` original (com `alpha = 1.0` para evitar tingimento indesejado).

---

## 5. Contrato de Fallback para Modelos Ausentes (`FR-021`)

Quando um `SceneObject` salvo referencia `AssetSource == ProjectImport` (ou `InternalCatalog`) cujo arquivo/ativo não exista mais ou esteja ilegível:
1. O cenário abre normalmente com todos os demais objetos intactos.
2. O objeto ausente é representado por um `MissingAssetMarker` (`1×1×1 m` estilizado em alta visibilidade, com legenda/tooltip de erro no Inspetor), na mesma posição, rotação, escala, pavimento e grupo.
3. O marcador permanece selecionável, movível, reagrupável e removível no editor.
4. O sistema exibe aviso `WarningCode.MissingSceneAssetFallbackApplied` com contagem dos recursos ausentes e **não** remove nem sobrescreve automaticamente a referência no arquivo salvo.
