# RetroDeepInventory

[English](README.en.md)

Logiciel d'inventaire pour une collection d'ordinateurs rétro : machines, périphériques, logiciels, ouvrages (livres, magazines, posters…), photos, documents et prix. Il fonctionne sur macOS (Apple Silicon), Windows et Linux, et garde tout sur ton ordinateur.

![Tableau de bord](docs/images/dashboard.fr.png)

## Documentation

- **[Guide de l'utilisateur](docs/fr/guide-utilisateur.md)** : remplir les fiches, chercher, exporter, imprimer des étiquettes, utiliser l'IA et le navigateur.
- **[Guide technique de l'administrateur](docs/fr/guide-administrateur.md)** : installer, ouvrir l'accès web, gérer les comptes, sauvegarder, lire les journaux, dépanner.

## Ce qu'il fait

- Des fiches complètes, avec état, accessoires, pannes, entretiens, prêts et ventes.
- Des exportations en PDF, Excel, LibreOffice, CSV, HTML et texte, et l'import d'un CSV ou d'une base.
- Une IA facultative, intégrée ou avec LM Studio et Ollama, pour remplir une fiche, chercher avec une phrase, répondre à une question et comprendre une panne. Elle peut lire Wikipédia et, avec une clé gratuite, chercher ailleurs sur Internet.
- Un accès depuis un navigateur, un téléphone ou une tablette, avec des comptes et des rôles.
- Des sauvegardes automatiques et un journal des opérations.
- Une interface en français et en anglais.

## Installer

Télécharge le fichier de ton système depuis les [releases](https://github.com/grmic/RetroDeepInventory/releases), puis suis les [étapes d'installation](docs/fr/guide-administrateur.md#installer).

## Lancer depuis le code

Il faut le [SDK .NET 10](https://dotnet.microsoft.com/download/dotnet/10.0), sous Windows, macOS Silicon ou Linux.

```sh
dotnet run --project src/RetroDeepInventory.Desktop
```

## Données personnelles

Chaque donnée enregistrée est classée dans le code avec `[PersonalData]` : personnes, contacts et lieux, prix, numéros de série, textes libres, fichiers. L'export de la base permet de garder, d'anonymiser ou d'exclure chaque groupe. Un test échoue si une nouvelle donnée n'est pas classée.

L'export peut être chiffré par mot de passe (AES-256-GCM, clé dérivée par PBKDF2-SHA512). Une base importée n'est jamais ouverte directement : elle est vérifiée, puis ses données sont recopiées dans une base neuve. La collection remplacée est gardée en sauvegarde.

Wikipédia reçoit seulement le nom et le fabricant de l'objet. Pour remplir une fiche, l'IA choisie reçoit en plus les choix proposés, et une photo réduite si tu as activé son envoi. Avec une clé Tavily, facultative, l'IA cherche aussi ailleurs sur Internet pour répondre à une question : Tavily reçoit le nom de l'objet et des mots de la question.

## Organisation du code

| Projet | Rôle | Peut dépendre de |
| --- | --- | --- |
| `Domain` | Règles de la collection | rien |
| `Application` | Cas d'usage, interfaces des modules | `Domain` |
| `Data.Sqlite` | Base de données | `Application` |
| `Files` | Photos, documents et fichiers de modèles | `Application` |
| `Online` | Mise à jour, Wikipédia, Tavily, LM Studio, Ollama et téléchargement des modèles | `Application` |
| `EmbeddedAi` | IA intégrée, avec LLamaSharp et llama.cpp | `Application` |
| `Pdf` | Fiche en PDF, dessinée avec Skia | `Application` |
| `Presentation` | Textes traduits et libellés, communs au logiciel et au navigateur | `Application` |
| `UI` | Écrans Avalonia | `Application`, `Presentation` |
| `Web` | Serveur et pages du navigateur | `Application`, `Presentation` |
| `Desktop` | Assemble les modules, lance l'application | tous |

`Architecture.Tests` vérifie ces dépendances à chaque compilation automatique.

## Développer

```sh
dotnet test
```

- **Textes :** aucun texte dans les écrans. Tout est dans `src/RetroDeepInventory.Presentation/Localization/Strings.resx`. L'anglais est dans `Strings.en.resx`. Une langue s'ajoute avec un fichier `Strings.xx.resx`, son code dans `AppLanguage.cs`, son nom dans `SettingsViewModel.cs` et ses listes dans `StarterLists.cs`. Les textes `Query_Field…`, `Query_Value…`, `Query_And`, `Query_Or`, `Query_Not` et `Query_Sort` sont les mots des requêtes, en un seul mot, séparés par « ; » : le premier s'affiche, les autres sont acceptés. Un test refuse un mot qui a deux sens. Les tests signalent les traductions manquantes.
- **Base :** après un changement du modèle, `dotnet tool restore` puis `dotnet ef migrations add NomDuChangement --context InventoryDbContext --project src/RetroDeepInventory.Data.Sqlite`. Les comptes web ont leur propre base : `--context AccountDbContext --output-dir Accounts/Migrations`.
- **Paquets :** les versions sont dans `Directory.Packages.props` et figées par les fichiers `packages.lock.json`. Une vulnérabilité connue fait échouer la compilation.
- **IA intégrée :** `RETRODEEPINVENTORY_MODELE=/chemin/modele.gguf dotnet test tests/RetroDeepInventory.EmbeddedAi.Tests` ajoute un essai avec un vrai modèle.
- **Bibliothèques :** une nouvelle bibliothèque doit être ajoutée avec sa licence à `THIRD-PARTY-NOTICES.txt`. Un test le vérifie.
- **Icône :** `python3 build/icon/draw.py` la redessine.
- **Télémétrie :** les outils de compilation d'Avalonia envoient des statistiques d'usage. `AVALONIA_TELEMETRY_OPTOUT=1` les désactive. L'application n'envoie aucune statistique.

## Publier une release

Sur GitHub, créer une release avec une étiquette comme `v0.1.0`. GitHub teste le code, construit les binaires pour les trois systèmes, vérifie que chacun démarre, puis les joint à la release avec leurs empreintes.

## Licence

[MIT](LICENSE), © 2026 Micg. Le logiciel est fourni tel quel, sans garantie, et l'auteur exclut sa responsabilité dans les termes de cette licence. Les bibliothèques utilisées gardent leur licence : voir [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).
