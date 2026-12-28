# RetroDeepInventory

Logiciel d'inventaire pour une collection d'ordinateurs rétro : machines, périphériques, logiciels, photos, documents et prix. Une IA locale permettra de dialoguer sur chaque machine.

Le projet débute. Cette version enregistre les machines, périphériques et logiciels, avec leurs prêts, pannes et ventes. Chaque type de fiche s'affiche aussi en liste, avec des colonnes au choix. Elle exporte une fiche ou un tableau en Excel, LibreOffice, CSV, HTML et texte, et importe un CSV ou une base.

## Remplir une fiche automatiquement

Deux boutons cherchent les valeurs d'une fiche (année, processeur, mémoire, etc.). L'utilisateur coche celles qu'il accepte, et une valeur déjà saisie n'est remplacée que s'il le demande.

- **Remplir via Internet :** lit l'encadré d'un article de Wikipédia, en anglais ou en français. Internet est désactivé au départ.
- **Remplir avec l'IA :** interroge [LM Studio](https://lmstudio.ai) ou [Ollama](https://ollama.com). Si Internet est autorisé, l'IA lit d'abord l'article de Wikipédia. Sinon, elle répond de mémoire et se trompe plus souvent, surtout avec un petit modèle.

La page « Configuration » règle Internet, l'IA, les choix proposés et l'emplacement des fichiers.

## Installer

Chaque [release](https://github.com/grmic/RetroDeepInventory/releases) contient une version prête à l'emploi, sans .NET à installer. `SHA256SUMS.txt` permet de contrôler les fichiers.

| Système | Fichier | Lancement |
| --- | --- | --- |
| macOS 14 ou plus, Apple Silicon | `osx-arm64.zip` | Ouvrir `RetroDeepInventory.app` |
| Windows, 64 bits | `win-x64.zip` | Extraire, puis ouvrir `RetroDeepInventory.exe` |
| Linux, 64 bits | `linux-x64.tar.gz` | Extraire, puis lancer `RetroDeepInventory/RetroDeepInventory` |

Les fichiers ne sont pas signés par un compte développeur, donc le système affiche un avertissement au premier lancement :

- **macOS :** après un premier essai, ouvrir Réglages Système > Confidentialité et sécurité, puis choisir « Ouvrir quand même ».
- **Windows :** choisir « Informations complémentaires », puis « Exécuter quand même ».

## Lancer depuis le code

Il faut le [SDK .NET 10](https://dotnet.microsoft.com/download/dotnet/10.0), sous Windows, macOS Silicon ou Linux.

```sh
dotnet run --project src/RetroDeepInventory.Desktop
```

## Données

Les données restent sur ton ordinateur, dans un dossier `RetroDeepInventory` :

| Système | Emplacement |
| --- | --- |
| macOS | `~/Library/Application Support/` |
| Windows | `%LOCALAPPDATA%\` |
| Linux | `~/.local/share/` |

Ce sont les emplacements de départ. La page « Configuration », partie « Fichiers », permet de créer ou d'ouvrir une autre base, et de choisir où se trouvent la base, les photos et documents, et les sauvegardes. Ces choix sont gardés dans `emplacements.json`, dans le dossier ci-dessus.

La variable d'environnement `RETRODEEPINVENTORY_DATA` choisit un autre dossier, par exemple pour un essai.

## Données personnelles

Chaque donnée enregistrée est classée dans le code avec `[PersonalData]` : personnes, contacts et lieux, prix, numéros de série, textes libres, fichiers. L'export de la base permet de garder, d'anonymiser ou d'exclure chaque groupe. Un test échoue si une nouvelle donnée n'est pas classée.

L'export peut être chiffré par mot de passe (AES-256-GCM, clé dérivée par PBKDF2-SHA512). Une base importée n'est jamais ouverte directement : elle est vérifiée, puis ses données sont recopiées dans une base neuve. La collection remplacée est gardée en sauvegarde.

Une recherche envoie seulement le nom et le fabricant de l'objet à Wikipédia, et la même chose avec les choix proposés à l'IA choisie.

## Organisation du code

| Projet | Rôle | Peut dépendre de |
| --- | --- | --- |
| `Domain` | Règles de la collection | rien |
| `Application` | Cas d'usage, interfaces des modules | `Domain` |
| `Data.Sqlite` | Base de données | `Application` |
| `Files` | Photos et documents | `Application` |
| `Online` | Mise à jour, Wikipédia, LM Studio et Ollama | `Application` |
| `UI` | Écrans Avalonia, partagés avec la future version Web | `Application` |
| `Desktop` | Assemble les modules, lance l'application | tous |

`Architecture.Tests` vérifie ces dépendances à chaque compilation automatique.

## Développer

```sh
dotnet test
```

- **Textes :** aucun texte dans les écrans. Tout est dans `src/RetroDeepInventory.UI/Localization/Strings.resx`. Une langue s'ajoute avec un fichier `Strings.xx.resx`, et les tests signalent les traductions manquantes.
- **Base :** après un changement du modèle, `dotnet tool restore` puis `dotnet ef migrations add NomDuChangement --project src/RetroDeepInventory.Data.Sqlite`.
- **Paquets :** les versions sont dans `Directory.Packages.props` et figées par les fichiers `packages.lock.json`. Une vulnérabilité connue fait échouer la compilation.
- **Télémétrie :** les outils de compilation d'Avalonia envoient des statistiques d'usage. `AVALONIA_TELEMETRY_OPTOUT=1` les désactive. L'application n'envoie aucune statistique.

## Publier une release

Sur GitHub, créer une release avec une étiquette comme `v0.1.0`. GitHub teste le code, construit les binaires pour les trois systèmes, vérifie que chacun démarre, puis les joint à la release avec leurs empreintes.

## Licence

[MIT](LICENSE), © 2026 Micg. Le logiciel est fourni tel quel, sans garantie, et l'auteur exclut sa responsabilité dans les termes de cette licence.
