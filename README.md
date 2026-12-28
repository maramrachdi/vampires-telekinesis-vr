# The Vampire's Telekinesis

Jeu en réalité virtuelle réalisé avec **Unity 6** (URP, OpenXR, XR Interaction Toolkit) et **Blender**, conçu pour Meta Quest 2 / 3 et PC VR. **Il se teste aussi sans casque, au clavier et à la souris.**

Vous êtes un vampire doué de télékinésie. Dans une forêt brumeuse, attirez des pierres magiques, brisez-les l'une contre l'autre pour trouver la clé cachée, puis ouvrez le château.

| | |
|---|---|
| ![Dialogue avec le guide](Docs/Images/1_dialogue.png) | ![Deux pierres tenues par télékinésie](Docs/Images/3_two_stones.png) |
| ![Les pierres se brisent](Docs/Images/4_smash.png) | ![La clé apparaît](Docs/Images/5_key.png) |
| ![La serrure du château](Docs/Images/6_lock.png) | ![Victoire](Docs/Images/7_victory.png) |

## Tester le jeu (sans casque)

**Prérequis :** Unity Hub avec une licence active (la licence Personal est gratuite) et l'éditeur **6000.3.31f1**.

1. Récupérer le projet :
   ```
   git clone https://github.com/maramrachdi/vampires-telekinesis-vr.git
   ```
2. Dans Unity Hub : **Projects > Add > Add project from disk**, choisir le dossier cloné, puis l'ouvrir. La première ouverture télécharge les packages et importe les modèles : elle demande une connexion Internet et plusieurs minutes.
3. Dans le menu d'Unity, cliquer sur **Vampire > 2. Open Game Scene** (`Assets/_Vampire/Scenes/VampireForest.unity`).
4. Appuyer sur **Play**, puis cliquer une fois dans la vue *Game*.

La scène est déjà construite : le menu *Vampire > 1* n'est pas nécessaire. Il la régénère entièrement et écrase les modifications faites à la main.

**Pour voir le jeu se jouer tout seul :** menu **Vampire > 4. Watch Automatic Playthrough** (un peu plus d'une minute).

## Commandes

| Action | Clavier et souris | Casque VR |
|---|---|---|
| Viser | souris | pointer la main |
| Attirer et tenir un objet | clic court gauche ou droit (une main par bouton) | maintenir la gâchette de la main |
| Lâcher | recliquer avec le même bouton | relâcher la gâchette |
| Cogner les deux pierres | **Espace**, un seul appui | rapprocher vivement les mains |
| Marcher | **Z Q S D** (WASD en QWERTY), Maj = plus vite | stick gauche |
| Monter / baisser les mains | **E / A** (E / Q en QWERTY) | bouger les mains |
| Tourner | souris | stick droit, gauche ou droite (45°) |
| Se téléporter | - | stick droit vers l'avant, puis relâcher |

## Déroulement d'une partie

1. Écouter le guide, qui explique la mission.
2. Viser une pierre et faire un clic gauche, puis viser une **autre** pierre et faire un clic droit.
3. Appuyer sur **Espace** : les deux pierres se brisent. Une pierre seule ne casse pas.
4. Il y a six pierres. Si la clé n'apparaît pas, recommencer avec une autre paire.
5. Attraper la clé et la porter jusqu'à la serrure du château, au bout du chemin.
6. Quand le message l'indique, lâcher la clé dans la serrure : la porte s'ouvre.

Une aide en bas de l'écran rappelle l'étape en cours en mode clavier et souris.

## Tests automatiques

Menu **Window > General > Test Runner > PlayMode > Run All** :

- `FullPlaythroughTest` joue la partie entière avec des mains scriptées.
- `KeyboardMouseTest` vérifie le mode clavier et souris : casser les pierres (cinq façons de jouer) et ouvrir le château.

## Version casque

- **PC VR :** connecter le casque avec un runtime OpenXR actif, puis appuyer sur Play.
- **Quest autonome :** installer le module *Android Build Support* (avec SDK/NDK et OpenJDK), activer le mode développeur du casque, lancer **Vampire > 3. Build Quest APK**, puis `adb install -r Builds/VampiresTelekinesis.apk`.

**Limite connue :** le jeu n'a pas encore été essayé sur un vrai casque et l'APK Quest n'a pas encore été générée. Le confort, la lisibilité des textes, les vibrations et la fluidité (objectif : 72 images/s sur Quest 2) restent à vérifier.

## Structure du projet

```
Assets/_Vampire/
  Scenes/       scène du jeu
  Scripts/      code du jeu : Core, Player, Telekinesis, Stones, Key, Castle, NPC, UI, Audio
  Editor/       configuration du projet et construction de la scène
  Tests/        tests automatiques
  Settings/     réglages de la télékinésie
  Models/ Textures/ Materials/ Shaders/ Audio/
BlenderSource/  fichiers .blend et scripts Python qui génèrent les modèles
Tools/          génération des sons et des icônes
Docs/Images/    captures du jeu
```

Les réglages de jeu (portée, vitesse d'attraction, vitesse de casse...) sont dans `Assets/_Vampire/Settings/TelekinesisSettings.asset`.

### Régénérer les ressources (facultatif)

```
blender -b --factory-startup -P BlenderSource/scripts/01_vampire.py
blender -b --factory-startup -P BlenderSource/scripts/02_world.py -- noprev
blender -b --factory-startup -P BlenderSource/scripts/03_guide.py
python Tools/generate_audio_and_icons.py      (nécessite numpy)
```

## Crédits

- Les corps du vampire et du guide sont sculptés à partir des *Human Base Meshes* de Blender Studio et de la communauté (indiqués CC0) : https://download.blender.org/demo/asset-bundles/human-base-meshes/
- Les autres modèles, textures, animations, sons et icônes sont générés par les scripts de ce dépôt.
