# FrameShift 1.24.1 Inventaire des correctifs depuis la 1.23.0

Document de préparation à la publication, arrêté au 20 novembre 2026 sur la révision `dc624be`. Le relevé couvre les 24 commits qui suivent le tag `v1.23.0`. La partie 1.24.1 décrit les changements intervenus depuis la 1.24.0. La partie 1.24.0 sert de récapitulatif pour les utilisateurs qui mettent directement à jour la 1.23.0.

## Correctifs préparés pour la 1.24.1

### Découpe vidéo et boucles

- **Sélection par temps ou par numéro d’image.** Les bornes de découpe s’appuient sur les images décodées, y compris à cadence variable. L’aperçu suit leurs horodatages pour les sélections par temps et pour les sources sans décompte exact. La fenêtre lance un comptage en arrière-plan lorsque le conteneur ne fournit pas le nombre d’images. L’export vérifie les bornes et refuse les sélections hors fichier. Cette validation corrige les exports qui contenaient une mauvaise image ou un MKV illisible.
- **Durée de la dernière image des MP4.** La découpe et les changements de vitesse conservent la durée d’affichage de la dernière image. Le témoin de quatre images dure 2,75 s après découpe, avec le son aligné sur l’image. Il dure 1,375 s à vitesse ×2 et 5,5 s à vitesse ×0,5.
- **Pistes et chapitres à la découpe.** Le son et l’image conservent leur synchronisation, y compris avec un décalage de départ et plusieurs pistes audio. Les sous-titres qui chevauchent la sélection sont rognés aux bornes. Les chapitres et les sous-titres conservés sont recalés sur le début de l’extrait. Une configuration AAC qui faisait bloquer FFmpeg passe par un réglage d’encodage adapté.
- **Découpe tardive et AV1.** La recherche par horodatage réduit le décodage avant le début de certains extraits tardifs. Le rendu vérifie que la recherche a sélectionné les bonnes images et reprend depuis le début si nécessaire. Le décodage CUDA des sources AV1 dispose d’un repli logiciel.
- **Aperçus et export de boucles.** La lecture des images d’aperçu et l’indexation sont bornées. Une pochette intégrée est exclue de la sélection du flux vidéo principal. L’export de boucles utilise des chemins de concaténation qui fonctionnent aussi lorsque le dossier contient un caractère `#`.

### Montage, conversion et compression vidéo

- **Assemblage de clips.** Le mode Automatique réencode les clips lorsque l’ordre des flux ou leurs matrices d’affichage rendent la copie incompatible. Cela évite les séquences indécodables et conserve l’orientation propre à chaque plan, y compris un miroir vertical. Le mode Copie refuse ces combinaisons. Lors de la normalisation, le son est recalé sur le premier affichage vidéo et les proportions sont conservées sur les sources à pixels non carrés. Les transferts SDR reconnus sont traités comme SDR, y compris sur des sources à large gamut.
- **Recadrage, rotation et redimensionnement.** Le recadrage emploie les dimensions après rotation dans l’aperçu et à l’export. Le redimensionnement à proportions verrouillées tient compte du rapport d’aspect des pixels et de l’orientation avant de produire des pixels carrés. La zone de recadrage suit les coordonnées demandées, même avec de la chrominance sous-échantillonnée.
- **Aperçus multi-angles et GIF.** Le recadrage, la rotation et la création de GIF affichent le premier flux vidéo réel, celui utilisé au rendu. L’export GIF prépare sa palette dans une passe distincte et vérifie l’issue des deux processus avant de publier.
- **Sous-titres lors des transformations.** Le recadrage, la rotation et le redimensionnement reprennent les règles de compatibilité des flux du conteneur de sortie. Les sous-titres compatibles sont conservés ou convertis. Les avertissements sont affichés et journalisés lorsqu’une piste doit être écartée. La conversion MP4 vers MKV convertit les pistes `mov_text` en SubRip et copie les sous-titres déjà compatibles.
- **Remultiplexage et dimensions.** La conversion peut reprendre en encodage logiciel lorsqu’une copie de flux échoue. Les chemins H.264 concernés complètent les dimensions impaires par remplissage, y compris pour les petits extraits. La conversion HEVC applique également ce remplissage lorsqu’il est nécessaire. Les éditeurs vidéo concernés reprennent sur CPU si NVENC refuse une source.
- **Vidéo entrelacée.** La conversion, la compression et la découpe désentrelacent les images signalées comme entrelacées en traitant les deux champs. Le témoin à 50 champs/s donne 100 images progressives en deux secondes, avec les bords du mouvement alignés.
- **Transparence ProRes.** Le recadrage, la rotation, le redimensionnement et la découpe d’un MOV transparent utilisent un encodage ProRes 4444 qui préserve le canal alpha.
- **Compression vidéo sous plafond.** Le calcul du débit tient compte du nombre de pistes audio et du débit vidéo minimal. Un budget irréalisable est refusé. L’interface précise que le fichier vidéo produit peut dépasser la taille visée jusqu’à 10 %.
- **Suppression et changement de vitesse.** Supprimer l’audio copie tous les autres flux. Le changement de vitesse conserve les flux vidéo, traite chaque piste audio avec sa propre fréquence, met à l’échelle les décalages et silences internes, puis recale les sous-titres et chapitres. Avec conservation de la hauteur, le traitement de la vidéo préserve aussi les pistes de quelques millisecondes. Le bip témoin de 10 ms produit 240 échantillons à vitesse ×2.

### Interpolation et traitements IA

- **Interpolation classique.** Les clips d’une à trois images produisent une vidéo décodable. Le filtre dispose des images de fin nécessaires et respecte la durée de la piste vidéo. Les pistes audio et de sous-titres sont conservées, ainsi que les pièces jointes MKV, dont les polices des sous-titres ASS.
- **RIFE et agrandissement vidéo.** Les chemins par images BMP et par flux d’images brut alignent le traitement sur une cadence régulière en tenant compte des horodatages de la source. Ils préservent le départ décalé de la vidéo, les proportions d’affichage et la durée vidéo lorsqu’une piste audio se termine plus tôt. Les sous-titres et les pièces jointes MKV sont repris. Les sources PQ, HLG ou SDR à large gamut prises en charge sont normalisées vers le SDR BT.709 avec un traitement adapté à leur courbe de transfert.
- **Ralenti RIFE.** Chaque piste audio est ralentie avec sa fréquence et son décalage propres. Les sous-titres et les chapitres suivent la nouvelle échelle de temps. RIFE et l’agrandissement vidéo gardent davantage de précision sur les cadences fractionnaires, ce qui évite une dérive mesurée sur les diaporamas. Le remplissage des dimensions impaires et l’encodage logiciel permettent de rendre les petits portraits qui échouaient en H.264. En mode automatique, l’échec du flux brut permet de reprendre avec les images BMP, tandis qu’une demande explicite de flux brut signale son échec.
- **Débruitage de l’audio d’une vidéo.** Le traitement remplace seulement la première piste audio, avec son décalage de départ et ses métadonnées. Il conserve les autres pistes, la vidéo, les sous-titres et les pièces jointes compatibles.
- **Séparation de sources.** Les fichiers OGG Vorbis sont décodés via FFmpeg en WAV flottant temporaire avant la séparation. Le fichier temporaire est nettoyé à la fin du traitement.

### Audio

- **AAC brut et WMA.** La découpe, l’inversion, la compression et les changements de hauteur et de vitesse acceptent ces deux formats avec un encodeur adapté.
- **Découpe de la première piste.** Les bornes et le rendu partagent le début de la piste comme origine. La découpe d’une piste qui commence après le conteneur fonctionne dès sa première seconde. Le résultat est vérifié avant publication pour écarter un M4A vide.
- **Précision WAV.** La copie de travail de l’éditeur audio conserve la fréquence, les canaux et la précision utiles au montage. La découpe finale, l’inversion, l’équilibrage du volume et les changements de vitesse ou de hauteur conservent les variantes PCM compatibles avec WAV. Les signaux faibles en 24 bits restent audibles et le WAV 5.1 conserve ses six canaux dans les parcours testés.
- **Extraction vers WAV.** Le PCM gros-boutiste compatible est converti vers son équivalent petit-boutiste. L’extraction des pistes FLAC et ALAC utilise la profondeur déclarée pour choisir le PCM, avec préservation exacte des échantillons sur les témoins 24 bits.
- **Hauteur et vitesse audio.** Le calcul s’appuie sur la piste audio par défaut, ou sur la première lorsque le fichier ne désigne aucune piste par défaut. Sa fréquence et sa durée pilotent les filtres. Les extraits très courts restent audibles après traitement.
- **Compression audio.** Le plafond en octets est vérifié sur le fichier produit. Un fichier déjà sous le plafond est copié. L’action réduit le débit si nécessaire et indique lorsqu’une cible est irréalisable. En M4A, le débit est partagé entre les pistes et la compression conserve leur langue et la piste par défaut. L’encodeur AAC reçoit une fréquence compatible, par exemple pour un ALAC à 37,8 kHz. La compression WAV multicanal dispose d’un profil PCM compatible.

### Sous-titres

- **SRT Windows-1252.** L’ajout d’une piste activable et l’incrustation décodent correctement les accents, la ponctuation et le symbole euro. Les fichiers UTF-8 et UTF-16 avec marque d’ordre des octets sont également pris en charge.
- **SRT avec coordonnées.** L’incrustation lit les horodatages suivis des champs de placement `X1`, `X2`, `Y1` et `Y2`. Les répliques restent visibles et suivent la mise en page choisie dans FrameShift.
- **QuickTime avec timecode.** L’ajout d’une piste activable conserve le MOV, le timecode `tmcd` et les sous-titres texte déjà présents dans les fichiers testés.

### Images, icônes, PDF et OCR

- **Chemins d’images littéraux.** Les actions sur les images et leurs aperçus ouvrent le fichier sélectionné même si son nom contient un motif comme `%03d`. Les noms de sortie conservent le nom attendu. L’extraction d’images vidéo distingue les caractères `%` du dossier des véritables numéros de séquence.
- **Images animées.** Les transformations d’images fixes signalent une entrée non prise en charge lorsqu’elles détectent plusieurs images dans un WebP ou un PNG. Cela évite un export limité à la première image.
- **Recadrage et orientation EXIF.** Le recadrage image respecte les coordonnées exactes, y compris si la chrominance est sous-échantillonnée. Le recadrage et l’aperçu PDF appliquent l’orientation EXIF d’un JPEG comme le rendu. L’export PDF sait intégrer un PNG 16 bits via une représentation intermédiaire compatible.
- **Compression d’images.** Le fichier mesuré retenu sous la taille cible est réutilisé sans seconde compression. L’annulation d’un élément est prise en compte entre les essais. Le profil de conversion PNG « Petit fichier » utilise le niveau de compression maximal. Le profil PNG de compression du même nom conserve les pixels transparents et semi-transparents.
- **Icônes ICO.** Les fonds blanc et noir s’appliquent aussi aux pixels transparents dans le rendu, conformément à l’aperçu.
- **OCR PDF.** La limite de 100 000 pages s’applique à la sélection entière, y compris sans plage explicite. Le calcul compte les pages distinctes lorsque les plages se chevauchent. Le test d’inclusion dans les cadres de texte a été simplifié pour éviter des allocations répétées.

### Fiabilité sous Windows et outil en ligne de commande

- Un échec individuel dans un lot est signalé sur le fichier concerné et le traitement continue pour les éléments suivants. Un lancement avec une longue sélection de fichiers passe par un canal qui évite la limite de longueur de la ligne de commande Windows.
- La compression audio, vidéo ou image en ligne de commande renvoie un code d’échec lorsque ses options sont invalides. Les profils de compression audio ou vidéo inconnus sont signalés sur la sortie d’erreur. Les messages distinguent mieux un média introuvable d’une absence de FFmpeg ou de FFprobe.
- FrameShift retente le nettoyage des fichiers temporaires brièvement verrouillés par Windows. La rotation et l’écriture du journal de diagnostic sont synchronisées entre les processus FrameShift d’une même session.
- Les chemins de dossiers de modèles IA contenant des caractères Unicode survivent à l’installation et sont relus dans les paramètres existants. L’application sait également relire les anciens fichiers de paramètres écrits dans la page de codes Windows. L’enregistrement remplace le fichier après écriture complète et l’interface indique un échec de sauvegarde avant d’afficher une nouvelle valeur.

### Accélérations intégrées

- **NVENC.** Certains encodages H.264 lourds et compatibles peuvent choisir NVENC pour la compression Équilibré, le changement de vitesse, l’incrustation de sous-titres et les cycles compacts des boucles naturelles. La sélection repose sur des critères propres à l’action, dont le format, la résolution et la disponibilité de l’encodeur. Un échec d’encodage permet de reprendre sur CPU.
- **CUDA expérimental pour l’agrandissement vidéo.** L’option est désactivée par défaut et proposée pour Real-ESRGAN General v3 ×4 et AnimeVideo v3 ×2. Elle utilise un fournisseur ONNX CUDA installé localement, avec CUDA 12 et cuDNN 9. Le traitement se replie sur DirectML puis sur CPU en cas d’échec. Les essais CUDA et TensorRT pour RIFE relèvent du dossier de recherche. [Plan de l’agrandissement vidéo](UPSCALE_VIDEO_PLAN.md) · [Recherche NVIDIA](NVIDIA_ACCELERATION_RESEARCH.md)

### Validation disponible

La compilation Release et 210 tests ciblés ont réussi sur les correctifs du commit `01eeacb`. Les 116 essais du dernier audit ont été rejoués. Les 109 exports produits passent le décodage strict et les fichiers d’entrée gardent leurs empreintes. La suite WinForms étendue a été interrompue après un blocage. La qualification du paquet de publication reste à compléter sur l’installeur 1.24.1 retenu. [Check-list de publication](RELEASE_CHECKLIST.md)

Les rapports donnent les entrées, les réglages et les résultats qui ont servi à reproduire chaque défaut. [Audit des encodages](AUDIT_ENCODAGES_2026-11-20.html) · [Contre-vérification des encodages](AUDIT_ENCODAGES_CONTRE_VERIFICATION_2026-11-20.html) · [Audit sur b0fbc02](AUDIT_ENCODAGES_B0FBC02.html) · [Audit après correctifs](AUDIT_ENCODAGES_APRES_CORRECTIFS_2026-11-20.html)

## Changements déjà livrés en 1.24.0

- **Langue après installation ou mise à jour.** Au premier lancement suivant une installation ou une réinstallation, le choix de l’installeur s’applique à l’interface dans le compte Windows de l’utilisateur, même si ce compte avait déjà enregistré une autre langue. L’application applique ce choix une fois par installation et par utilisateur. Les changements de langue ultérieurs dans les paramètres sont pris en compte.
- **Huit langues dans l’application et l’installeur.** Le français, le japonais et l’indonésien s’ajoutent à l’anglais, au chinois simplifié, à l’espagnol, au portugais du Brésil et au russe. Les fenêtres, le module de sous-titrage, l’installeur et les menus de l’Explorateur utilisent les catalogues correspondants.
- **Maintenance des traductions.** Le parcours hors ligne exporte, contrôle et importe les traductions en CSV, avec aperçu et sauvegardes. L’import conserve les modifications récentes lorsque les cellules reçues sont inchangées, détecte les conflits et recrée les entrées manquantes des ressources et de l’installeur. Les libellés liés des menus sont protégés et les brouillons de nouvelles langues restent isolés avant activation. Git préserve les octets des CSV utilisés pour les empreintes. Cinq descriptions d’actions qui étaient en français dans le catalogue anglais ont été rétablies en anglais. [Validation du parcours de traduction](TRANSLATION_WORKFLOW_VALIDATION.md)
- **Équilibrer le volume.** L’action ajoutée en 1.24.0 réduit l’écart entre les passages faibles et forts sur les fichiers audio ou vidéo. Elle traite les pistes audio en une passe, préserve leur disposition stéréo ou multicanal et copie la vidéo et les autres flux compatibles. Elle propose trois intensités, avec le réglage Modéré par défaut, et une icône dédiée dans les menus Windows. [Guide Équilibrer le volume](BALANCE_VOLUME.md)

La 1.24.0 a été publiée le 11 novembre 2026. Les notes approuvées et le détail de son installeur sont archivés avec cette version. [Notes 1.24.0 en français](RELEASE_NOTES_1.24.0.fr.md) · [Qualification 1.24.0](RELEASE_QUALIFICATION_1.24.0.md)

## Repères Git pour la publication

| Historique | Commits |
| --- | --- |
| Publication 1.23.0 et documentation 1.24.0 | `9e7b676`, `07e4dbd`, `04f4ed8`, `a4728f5` |
| Équilibrage du volume livré en 1.24.0 | `bded038` |
| Traductions, import CSV et langue d’installation livrés en 1.24.0 | `a9274d2`, `4c39e47`, `e57903b`, `4ec9deb`, `a585e4e`, `8906483` |
| Interface historique désignée comme référence pour la 1.24.1 | `2e57e9a` |
| Horodatages, découpe, pistes, boucles et passage de la version à 1.24.1 | `1f3b77c`, `72d8df1` |
| Nettoyage et accélérations intégrées | `87dc505`, `e44f07f`, `c91a7f0` |
| Relevés de performance et recherche NVIDIA | `5d6b810`, `aaf3a5f`, `246b8d6` |
| Correctifs issus des audits du 20 novembre et fichiers témoins | `ba18356`, `b0fbc02`, `01eeacb`, `dc624be` |

Les tags `v1.23.0` (`b1a7f98`) et `v1.24.0` (`04f4ed8`) délimitent la partie déjà publiée. La partie 1.24.1 couvre `v1.24.0..dc624be`. [Statut de l’interface](UI_EXPERIMENT_STATUS.md) · [Historique des versions](CHANGELOG.md)
