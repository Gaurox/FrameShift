# Accélération NVIDIA — recherches en cours

**État au 18 novembre 2026 — travaux en pause.** Les mesures ci-dessous ont été
faites sous Windows sur une GeForce RTX 5090 (32 Gio, pilote 617.42). Le
prototype RIFE reste un banc d’essai. Les deux changements livrés sont la
sélection NVENC sur certains réencodages H.264 et l’option CUDA expérimentale
pour deux variantes d’Upscale Video.

## FFmpeg et NVENC

NVDEC décode la vidéo, CUDA exécute les traitements sur le GPU et NVENC encode
la vidéo. Balance Volume ne réencode que l’audio lorsque la vidéo peut être
copiée. NVENC n’accélère ni le filtre audio ni une copie de flux. Pour les
conversions, coupes et assemblages, la copie reste le chemin le plus direct
lorsqu’elle respecte le format et la précision demandés. [Guide FFmpeg de NVIDIA](https://docs.nvidia.com/video-technologies/video-codec-sdk/13.1/ffmpeg-with-nvidia-gpu/)

### Resize Video

Le chemin actuel a été conservé après un essai NVDEC → `scale_cuda` → NVENC
sur des clips de 20 s. Les passages stabilisés donnaient les ordres de grandeur
suivants.

| Source → cible | Chemin actuel | Chaîne CUDA stabilisée |
|---|---:|---:|
| H.264 4K60 → 1080p60 | 4,19 s | 4,08 s |
| HEVC 4K60 → 1080p60 | 4,18 s | 4,07 s |
| H.264 1080p30 → 720p30 | 1,12 s | 1,12 s |

La série initiale a aussi enregistré des passages CUDA à 8–12 s. Le test avec
panne simulée a terminé sur CPU avec les dimensions, la cadence, la durée et
l’audio attendus. Le dossier de travail restant après annulation a été relié à
un verrou transitoire Windows. Le commit `87dc505` ajoute des tentatives de
nettoyage et un test de régression dans `OutputOperationTests`.

### Compression, vitesse, sous-titres et boucles

Le commit `e44f07f` préfère NVENC sur des réencodages H.264 qualifiés et
conserve une nouvelle tentative CPU en cas d’échec. La sélection tient compte
du codec, du débit, des dimensions et de la compatibilité de l’image. Les
conditions exactes sont dans le code des actions et dans
`ConversionActionHelper`. [Sélection et repli](../src/FrameShift/Core/Actions/ConversionActionHelper.cs)

| Export qualifié, vérification de l’intégration | CPU | Sélection automatique |
|---|---:|---:|
| Compression H.264, synthétique 4K60 de 20 s | 10,17 s | 8,11 s |
| Changement de vitesse, même source | 10,37 s | 8,08 s |
| Incrustation de sous-titres, même source | 10,99 s | 8,19 s |
| Export de boucle de 16 s, même source | 14,76 s | 5,39 s |
| Compression H.264, 1080p25 de 13,24 s | 2,08 s | 0,90 s |

Le réglage NVENC a été calibré par rapport au poids et à la qualité, car un CQ
égal au CRF CPU produisait des fichiers sensiblement plus gros. Sur le 4K60,
l’essai CPU de qualité donnait 97,8 Mo et 93,77 VMAF. Dans la série avec preset
NVENC `p4`, le réglage à poids proche donnait 97,3 Mo et 93,41 VMAF en
environ 8,0 s. La démo déjà compressée de 56,23 s favorisait le CPU
(2,37 s contre environ 2,98 s avec NVENC `p4` à poids proche).
L’injection d’une panne NVENC a confirmé le repli dans la série de validation
pour vitesse, incrustation, compression et boucle VFR.

## CUDA pour les actions IA

Le travail livré est documenté dans [Upscale Video](UPSCALE_VIDEO_PLAN.md).
Le commit `c91a7f0` ajoute l’option CUDA pour **General v3 ×4** et
**AnimeVideo v3 ×2**, avec DirectML par défaut et repli CUDA → DirectML → CPU
quand l’option est activée. Les mesures détaillées d’Upscale Video sont
conservées dans les commits `5d6b810` et `aaf3a5f`. En régime établi, le
gain mesuré allait d’environ 7 à 19 % selon le modèle et l’extrait. Les premiers
essais avec un cache CUDA vide prenaient environ 49–52 s.

Pour le reste de l’IA, la qualification doit se faire par action et par
modèle. RIFE, OCR et les outils de détourage ou de suppression d’objet ont
leurs propres formes d’entrée et contraintes de repli. Separate Audio
configure DirectML dans son propre moteur et Create Subtitles a un worker
dédié. La présence d’une session DirectML donne un point de départ pour un
essai CUDA. Elle ne prouve ni le gain de bout en bout ni la compatibilité de
tous les modèles. [Sessions ONNX communes](../src/FrameShift/Core/AI/OnnxProviderHelper.cs) · [Documentation des sous-titres](CREATE_SUBTITLES.md)

## RIFE v4.26 ×2 — ONNX Runtime CUDA

Les essais courts utilisent le modèle du catalogue, le pipe RGB24 et les
mêmes réglages NVENC. Les entrées font 1 s en 1080p (24 images) et 0,67 s en
4K (16 images), à 24 i/s. Les sorties attendues sont 47 et 31 images à 48 i/s.

| Premier export de chaque variante | 1080p | 4K |
|---|---:|---:|
| DirectML 1.24.4, référence du test depuis les sources | 2,76 s | 3,20 s |
| CUDA 1.24.4 du paquet Microsoft, cache vide | 51,43 s | 54,45 s |
| CUDA 1.24.4, cache partagé avec General v3 puis entre résolutions | 6,52 s | 3,80 s |
| CUDA 1.27.0 natif `sm_120a`, CUDA 13, cache vide | 17,75 s | 17,70 s |
| CUDA 1.24.4, noyaux PTX recompilés en `sm_120`, cache vide | 14,48 s | 16,60 s |
| CUDA 1.24.4 compilé depuis les sources, `sm_120a`, cache vide | **13,91 s** | **16,44 s** |
| Même DLL compilée depuis les sources, nouveau processus avec cache déjà rempli | 8,59 s | 10,31 s |

La DLL 1.24.4 de Microsoft contient des noyaux natifs jusqu’à `sm_89` et du
PTX `sm_90`. La compilation par le pilote sur la 5090 explique une grande
partie du coût évité par le cache partagé ou le code natif. Les 13 à 16 s du
nouveau chemin couvrent encore le démarrage de la première inférence et
l’export. Le réglage cuDNN `HEURISTIC` n’a pas accéléré ce démarrage. En 4K,
la première paire restait à 14,2 s et l’export de 12 s passait de 47,77 s à
48,51 s. [Cache et JIT CUDA](https://docs.nvidia.com/cuda/blackwell-compatibility-guide/index.html) · [Options CUDA d’ONNX Runtime](https://onnxruntime.ai/docs/execution-providers/CUDA-ExecutionProvider.html)

La DLL 1.27.0 a échoué au chargement dans DirectML 1.24.4 avec l’erreur
Windows 1114. Le banc a pu terminer sur DirectML au chargement et, après une
panne CUDA pendant l’inférence, en relançant l’export dans un processus
séparé. Les deux variantes natives **1.24.4** ont permis le repli dans le même
processus. Une limite mémoire injectée après trois paires réussies a
déclenché une vraie erreur CUDA. DirectML a repris la paire en échec avec le
même décodeur et le même encodeur. Les sorties ont conservé les images
attendues, les horodatages et les paquets audio.

Sur deux extraits synthétiques de 12 s, le débit CUDA est environ 15 % plus
élevé après démarrage. Avec cache vide, les temps mesurés sont de 20,82 s
contre 10,87 s en DirectML en 1080p et de 47,77 s contre 40,80 s en 4K.
L’extrapolation place le point d’équilibre vers 2 min en 1080p et 30 s en 4K.
Sur 10 min, elle estime un gain CUDA de 43 s en 1080p ou 4 min en 4K.

### Refaire le build 1.24.4 natif

Le paquet Microsoft 1.24.4 référence le commit
`2d924974ef147392ced8409d36bd6d2e7fcc8a74`. Une archive de son
arborescence est disponible chez Software Heritage. Le build réussi utilise
CUDA 12.9.86, cuDNN 9.10.2, MSVC 14.44, CMake et Ninja. Configurer la version
Release avec `--build_shared_lib --use_cuda --skip_tests` et
`CMAKE_CUDA_ARCHITECTURES=120-real`, puis construire la cible
`onnxruntime_providers_cuda`. Le CMake de cette version normalise la cible en
`120a-real`. `cuobjdump --list-elf` a confirmé 200 images natives `sm_120a`.
Le banc charge cette seule DLL avec le runtime DirectML Microsoft 1.24.4.
[Paquet Microsoft](https://www.nuget.org/packages/Microsoft.ML.OnnxRuntime.DirectML/1.24.4) · [Commit archivé](https://archive.softwareheritage.org/api/1/revision/2d924974ef147392ced8409d36bd6d2e7fcc8a74/)

Sous Windows, le compilateur CUDA doit recevoir les chemins complets de
`nvcc.exe` et de `cl.exe`, avec des slashs pour
`CMAKE_CUDA_HOST_COMPILER`. Le MSVC 14.51 installé faisait planter
`cudafe++` dans cette configuration. Le kit CUDA local inclut cuSPARSE et
cuDNN. La DLL expérimentale issue du build a pour SHA-256
`A526C44306858EDC8FFDE45AA4C9F4403B68ED85BB7738FDBF81402E8E5ED42A`.
Le prototype de recompilation des PTX produit séparément une DLL
expérimentale reconstruite à partir du paquet, avec du code natif `sm_120`.

## RIFE v4.26 ×2 — TensorRT pour RTX

Le prototype utilise le même ONNX RIFE v4.26 ×2, avec entrées et sortie FP32,
TF32 autorisé et profil fixe `1×3×2176×3840` après padding de la vidéo 4K.
TensorRT pour RTX 1.7.1.116 (CUDA 12) construit un moteur à partir du modèle.
Le test de calcul isolé répète 24 paires issues de neuf images réelles du clip
synthétique. Avec le moteur chargé, DirectML prend 88,5 ms par paire,
TensorRT 43,3 ms avec transferts RAM ↔ VRAM et 22,9 ms avec images en VRAM.
Le moteur a été construit en 0,8 s et chargé avec son contexte en 2,5 s après
redémarrage. Il occupe environ 29 Mo. Les deux DLL NVIDIA testées totalisent
environ 221 Mo, hors prérequis CUDA. [Guide TensorRT pour RTX](https://developer.nvidia.com/tensorrt-rtx)

| Export complet du clip 4K de 12 s, 24 → 48 i/s | Temps total | Première paire |
|---|---:|---:|
| DirectML | 40,74 s | 2,64 s |
| ONNX Runtime CUDA 1.24.4 natif | 48,89 s | 14,28 s |
| TensorRT pour RTX, construction du moteur incluse | **31,44 s** | 6,20 s |
| TensorRT pour RTX, moteur en cache, processus relancé | **31,95 s** | 4,59 s |

L’export conserve le pipe FFmpeg existant et NVENC H.264 `p4`, CQ 18,
`yuv420p`. Un processus Python de test reçoit les tenseurs via mémoire
partagée, exécute TensorRT, puis restitue le tenseur de sortie. Les quatre
exports produisent 575 images à 48 i/s. Les deux sorties TensorRT ont les mêmes
horodatages et les mêmes SHA-256 des paquets audio que la sortie DirectML.
Le PSNR vidéo par rapport à DirectML est de 57,29 dB sur le clip. Chaque ligne
correspond à un seul passage. Le cache avance la première paire, avec un écart
de seulement une demi-seconde entre les deux temps totaux.

**Décision de pause.** Sur ce clip, TensorRT réduit le temps d’export d’environ
22 %, sous le repère de 25 % proposé pour justifier l’intégration. La durée
des tests, leur contenu synthétique, le profil fixe et le processus
expérimental limitent la portée du résultat. Le repli TensorRT en cours
d’export et l’annulation restent à qualifier avant toute intégration.

## Reprendre le travail

1. Rejouer la comparaison DirectML / TensorRT sur un vrai extrait 4K et
   plusieurs passages alternés. Mesurer le premier export sans moteur puis
   les redémarrages avec cache. Comparer qualité, VRAM, temps par phase et
   taille du pack Windows. Couvrir mouvements rapides, détails fins et
   changements de plan. L’ancien essai PyTorch FP16 intégral a échoué aux
   critères qualité. Évaluer une précision mixte séparément.
2. Garder les réglages d’encodage identiques. Utiliser le même ONNX que le
   catalogue et contrôler SHA-256, cadence, nombres d’images, PTS, durée et
   paquets audio. L’identifiant est `rife-v426-x2`, et le SHA-256 du fichier
   est dans [RifeModelCatalog](../src/FrameShift/Core/AI/VideoInterpolation/RifeModelCatalog.cs).
3. Profiler les transferts dans Nsight. Le pipeline convertit les deux
   images de chaque paire en FP32 côté CPU, y compris l’image reprise de la
   paire précédente. En 4K, les conversions CPU comptaient pour environ
   4,6 s lors du test CUDA de 12 s. Tester la réutilisation du tenseur
   précédent et les buffers persistants avec I/O Binding avant une refonte
   NVDEC → RIFE → NVENC entièrement en VRAM. L’export TensorRT avait déjà
   ramené l’inférence avec transferts d’environ 25,5 s à 12,5 s face à
   DirectML. [ONNX Runtime I/O Binding](https://onnxruntime.ai/docs/performance/tune-performance/iobinding.html) · [NVIDIA Nsight Systems](https://docs.nvidia.com/nsight-systems/UserGuide/index.html)
4. Si le gain justifie une intégration, qualifier une option NVIDIA avec
   DirectML par défaut. Prévoir le cas des autres GPU, l’annulation, le
   nettoyage et un repli en cas d’échec en cours de flux. Un pack optionnel
   pourrait évoluer séparément de l’installateur principal. Son cache de
   moteurs doit tenir compte du modèle, des dimensions, du GPU et des
   versions des bibliothèques. [Cache des moteurs TensorRT](https://onnxruntime.ai/docs/execution-providers/TensorRT-ExecutionProvider.html#trt_engine_cache_enable)

### Retrouver les essais locaux

Les chemins ci-dessous sont relatifs à la racine du projet. Ce sont des
artefacts de travail Git-ignorés, qui peuvent manquer sur un nouveau clone.
Les tableaux de ce document conservent les résultats utiles dans Git.

| Sujet | Bancs et journaux locaux |
|---|---|
| Resize, compression et sélection NVENC | `scratch/resize-cuda-5090-20261118/` (`mesures.csv`, `mesures-cache.csv`, `annulation.csv`), `scratch/compression-h264-5090-20261118/`, `scratch/nvenc-validation/validation.csv` et `scratch/nvenc-quality/qualite.csv` |
| Upscale CUDA | `scratch/cuda-ai-pilot/`, `scratch/cuda-general-v3/`, `scratch/upscale-cuda-integration/` |
| RIFE CUDA et cache partagé | `scratch/cuda-rife-x2/`, dont `sm120-baseline-8a590618/` et `startup-81c65ce7/`, et `scratch/cuda-rife-sm120/runs-f3683bef/` |
| RIFE CUDA 1.24.4 natif | `scratch/ort1244-sm120/` (`build_from_source.cmd`, `RunSource.ps1`, `build_native.py`), `runs-60c18f6f/` pour la compilation depuis les sources et `runs-a89c6ba2/` pour les noyaux recompilés |
| RIFE débit et cuDNN | `scratch/cuda-rife-duration/runs-35bbcd4b/` et `scratch/cuda-rife-duration/heuristic-9a4df8b5/` |
| TensorRT isolé et export complet | `scratch/rife-tensorrt/bench.py` et `measurements.txt`, `scratch/rife-trt-export/` avec `worker.py` et `runs-244b286f/export.log` |

### Relancer l’export TensorRT sur le poste de test

Compiler `scratch/rife-trt-export/Benchmark.csproj` en Release avec .NET 8
et la sortie Release win-x64 de FrameShift. Placer à côté du binaire du banc
les bibliothèques ONNX Runtime DirectML 1.24.4 de
`scratch/cuda-rife-x2/runtime-proof/` (`onnxruntime*.dll` et `DirectML.dll`).
Le worker Python 3.11 utilise PyTorch CUDA et les wheels Windows
`tensorrt-rtx-cu12-libs` et `tensorrt-rtx-cu12-bindings` 1.7.1.116 extraites
dans `scratch/rife-tensorrt/packages/`. Il repère le kit CUDA 12.9 installé
pour les essais dans `scratch/ort1244-sm120/cuda/`. [Bibliothèques NVIDIA sur PyPI](https://pypi.org/project/tensorrt-rtx-cu12-libs/1.7.1.116/) · [Bindings NVIDIA sur PyPI](https://pypi.org/project/tensorrt-rtx-cu12-bindings/1.7.1.116/)

Depuis un dossier de mesures neuf contenant `Source été 2160p.mp4` (288
images, repris de `scratch/cuda-rife-duration/runs-35bbcd4b/`) et le modèle
`rife_v426_x2.onnx`, utiliser la commande suivante. Définir
`CUDA_CACHE_PATH` vers un dossier neuf et rendre les DLL CUDA 12 et cuDNN 9
accessibles sur le `PATH` du banc. Le dernier argument désigne le moteur
construit pendant le premier export, puis relu par le processus suivant.

```powershell
& $dotnet $benchmark $repo $nativeCudaProvider 3840 export 288 $python $worker (Join-Path $PWD 'rife-fp32.engine')
```

`$benchmark` est le `FrameShift.Tests.dll` de ce banc, `$worker` son
`worker.py`, et `$nativeCudaProvider` le fournisseur CUDA 1.24.4 décrit plus
haut. Pour le test ONNX CUDA indépendant, depuis le dossier du banc
`cuda-rife-x2` qui contient les petits clips, les arguments sont
`$repo $nativeCudaProvider 1920 restart` ou
`$repo $nativeCudaProvider 3840 restart` pour
`runtime-proof/FrameShift.Tests.dll`. Remplacer `restart` par
`recovery-inference` pour reproduire le repli DirectML.
