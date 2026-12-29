# RetroDeepInventory

Logiciel d'inventaire pour une collection d'ordinateurs rétro : machines, périphériques, logiciels, photos, documents et prix. Une IA locale aide à remplir les fiches et à comprendre une panne.

Cette version enregistre les machines, périphériques et logiciels, avec leurs prêts, pannes, entretiens et ventes. Chaque type de fiche s'affiche aussi en liste, avec des colonnes au choix. Elle exporte une fiche en PDF avec ses photos, une fiche ou un tableau en Excel, LibreOffice, CSV, HTML et texte, et importe un CSV ou une base.

## Voir l'essentiel d'un coup d'œil

Le « Tableau de bord » s'ouvre au démarrage. Il compte les objets, additionne les dernières estimations et les prix payés, monnaie par monnaie, et liste les prêts en cours, les pannes et les entretiens des 30 prochains jours. Les retards sont en tête. Un clic ouvre la fiche. Les objets vendus ne sont pas comptés. Dans le navigateur, un compte qui ne voit pas les données personnelles n'a que le nombre d'objets et ceux en panne.

## Imprimer des étiquettes

Dans « Export et import > Étiquettes », choisis des objets : le logiciel crée une planche A4 pour Word ou LibreOffice, à retoucher puis à imprimer. Le bouton « Exporter » d'une fiche mène aussi à son étiquette, et le navigateur en propose pour la liste affichée ou pour une fiche. Chaque étiquette porte le nom de l'objet, son fabricant, son année et un code QR.

- **Code QR :** l'appareil photo d'un téléphone y lit l'adresse de la fiche, et le navigateur l'ouvre après la connexion. Le serveur web doit être démarré, et le téléphone doit être sur le même réseau.
- **Adresse :** le logiciel propose le nom de l'ordinateur (`https://mon-mac.local:8443`), car une adresse IP peut changer. Si tu renommes l'ordinateur ou changes le port, les étiquettes déjà collées ne marchent plus.
- **Planches :** 63,5 × 33,9 mm (24 par page), 63,5 × 38,1 mm (21), 70 × 37 mm (24), 99,1 × 38,1 mm (14) et 99,1 × 57 mm (10). « Première étiquette libre » réutilise une planche entamée.
- **Impression :** à 100 %, sans « ajuster à la page », avec un premier essai sur du papier ordinaire.

## Suivre l'entretien

La fiche d'une machine ou d'un périphérique garde les entretiens faits et à faire, comme retirer une pile ou remplacer des condensateurs. Quand la date prévue arrive, « Entretien à faire » apparaît au-dessus de la liste et n'affiche que les objets concernés. Un entretien sans date est à faire tout de suite.

## Sauvegarder

La page « Configuration », partie « Sauvegarde », règle les sauvegardes automatiques : activation, fréquence, nombre de versions, copie des photos et dossier. Au départ, la base est copiée une fois par jour si elle a changé, et 10 versions sont gardées. Les photos ne sont copiées que si tu le demandes.

Pour revenir à une version, importe son fichier `.zip` dans « Export et import », « Base de données ». Une copie de sécurité est aussi faite avant chaque import et chaque mise à jour de la base.

## Remplir une fiche automatiquement

Deux boutons cherchent les valeurs d'une fiche (année, processeur, mémoire, etc.). L'utilisateur coche celles qu'il accepte, et une valeur déjà saisie n'est remplacée que s'il le demande.

- **Remplir via Internet :** lit l'encadré d'un article de Wikipédia, en anglais ou en français. Internet est désactivé au départ.
- **Remplir avec l'IA :** interroge le modèle choisi dans la page « Configuration ». Si Internet est autorisé, l'IA lit d'abord l'article de Wikipédia. Sinon, elle répond de mémoire et se trompe plus souvent, surtout avec un petit modèle.

Un logiciel a une plate-forme (MSX, Amiga, Commodore 64), un type (jeu, utilitaire), un genre (shoot'em up, traitement de textes) et un support (cassette, disquette, cartouche, ROM). Ces listes et celle des fabricants et éditeurs se modifient dans « Configuration », « Choix proposés ». Le même nom peut exister sur plusieurs plates-formes, et chacune peut avoir plusieurs exemplaires.

Les photos d'iPhone au format HEIC sont acceptées. Chaque photo est convertie en JPEG à l'ajout, sans le lieu de prise de vue. L'original n'est pas gardé dans la collection.

## Consulter la collection depuis un navigateur

Le mode serveur donne accès à la collection depuis un téléphone, une tablette ou un autre ordinateur, toujours en HTTPS. Chaque compte a un rôle, et tous les rôles peuvent lire la collection. Au départ, il y en a trois :

| Droit | Consultation | Lecteur et utilisateur IA | Administration |
|---|---|---|---|
| Créer et modifier les fiches et les photos | non | non | oui |
| Supprimer des fiches | non | non | oui |
| Remplir une fiche avec l'IA ou via Internet | non | non | oui |
| Voir les données personnelles | non | non | oui |
| Exporter les listes et les fiches | oui | oui | oui |
| Chercher avec une phrase et l'IA | oui | oui | oui |
| Discuter avec l'IA | non | oui | oui |

Dans « Configuration », « Serveur », « Rôles », ou dans « Configuration », « Rôles » dans le navigateur, un administrateur crée des rôles et coche leurs droits. Le changement agit tout de suite. Seul le rôle Administration est fixe : il garde tous les droits et gère seul les comptes et les rôles.

Les conversations d'un compte qui peut modifier les fiches sont dans la base, comme celles du logiciel. Celles des autres comptes restent en mémoire, et disparaissent à l'arrêt du serveur. L'IA ne reçoit alors que ce que ce compte peut voir.

La page « Configuration », partie « Serveur », crée les comptes, démarre et arrête le serveur, et installe un certificat. Sans interface, deux commandes suffisent :

```bash
RetroDeepInventory user add NOM --role administration      # ou reader, reader-ai, ou le nom d'un autre rôle
RetroDeepInventory server
```

Depuis le code source, remplace `RetroDeepInventory` par `dotnet run --project src/RetroDeepInventory.Desktop --`.

- **Photos et documents :** un compte qui peut modifier les fiches y ajoute aussi des photos et des documents, par exemple une facture. Un PDF ou une image s'ouvre dans le navigateur, les autres documents se téléchargent. Seuls les comptes qui voient les données personnelles ont accès aux documents.
- **Exporter :** la liste affichée, avec sa recherche et son tri, se télécharge en Excel, LibreOffice, CSV, HTML ou texte, et une fiche aussi en PDF. Les listes Excel, LibreOffice et HTML peuvent contenir la photo principale de chaque objet. Un compte qui ne voit pas les données personnelles obtient un fichier sans elles, et des fiches sans photos. L'export de la base entière se fait dans le logiciel.
- **Comptes :** le serveur refuse de démarrer sans compte Administration, et aucun mot de passe n'existe au départ. Sans le droit de les voir, un compte n'a pas accès aux données personnelles : prix, propriétaires, vendeurs, emplacements, numéros de série, notes, pannes, prêts et documents. Le logiciel lui-même reste sans mot de passe.
- **Réseau :** le serveur écoute sur `0.0.0.0`, port 8443, donc sur toutes les cartes réseau. `--port` change le port et `--local` refuse les autres appareils.
- **Certificat :** le serveur crée le sien. Le navigateur affiche donc un avertissement à la première visite. Pour l'éviter, installe ton propre certificat avec sa clé privée (`.pfx`, `.p12` ou `.pem`).
- **Sauvegarde :** les sauvegardes automatiques copient aussi les comptes et les rôles, dans un fichier `.comptes` à part, sans aucun mot de passe lisible. La page « Serveur » les importe, et exporte les comptes dans un fichier chiffré.
- **Fichiers :** les comptes et le certificat sont dans le sous-dossier `serveur` du dossier de l'application, jamais dans la collection ni dans ses exports.

### Configurer depuis le navigateur

Un compte Administration trouve « Configuration » dans le menu du navigateur : langue du logiciel, Internet, IA, choix proposés, sauvegarde, port du serveur, comptes, rôles et journaux. Pour la sécurité, les emplacements des fichiers, le certificat et le téléchargement des modèles se changent seulement dans le logiciel, sur l'ordinateur du serveur.

## Suivre les opérations dans les journaux

« Configuration », « Journaux » montre qui a fait quoi, et quand. Trois journaux existent, dans le dossier `journaux` des données :

- **Audit**, toujours actif : fiches, listes, exportations, sauvegardes, comptes, réglages, connexions acceptées et refusées, dans le logiciel, le navigateur et la ligne de commande. Pour une fiche, il donne les champs modifiés, jamais leurs valeurs. Il n'est ni dans la collection, ni dans ses exportations.
- **Accès**, à activer : chaque demande reçue par le serveur web, avec l'adresse de l'appareil et le compte. Les mots cherchés n'y sont pas.
- **Logiciel** : messages techniques, avec quatre niveaux de détail. Le changement agit tout de suite.

Les journaux sont gardés 12 mois. Tu peux choisir 1 mois, 3 mois ou toujours.

## Choisir une IA

La page « Configuration », partie « IA », propose trois moteurs :

- **Intégrée au logiciel :** aucun autre logiciel à installer. La page conseille un modèle selon la mémoire de l'ordinateur, le télécharge depuis Hugging Face et vérifie son empreinte SHA-256. Un fichier GGUF déjà présent dans le dossier des modèles est reconnu.
- **[LM Studio](https://lmstudio.ai) ou [Ollama](https://ollama.com) :** le logiciel utilise leurs modèles.

L'IA intégrée utilise la carte graphique d'un Mac Silicon. Sous Windows et Linux, elle utilise seulement le processeur et répond plus lentement : LM Studio ou Ollama sont plus rapides avec une carte graphique. Le modèle quitte la mémoire après cinq minutes sans question.

## Discuter avec l'IA

Chaque fiche enregistrée a ses conversations, gardées dans la base. Une fiche de panne a aussi un bouton « Demander l'aide de l'IA ».

- **Sujets :** l'IA classe d'abord la question, et l'application écarte celles sans rapport avec la collection ou l'informatique. Ce filtre peut se tromper, surtout avec un petit modèle.
- **Données envoyées à l'IA :** fiche technique, modifications, accessoires et pannes. Jamais les prix, les personnes, les lieux, le numéro de série ni les notes.
- **Export :** les conversations sont exclues d'un export de la base, sauf si l'utilisateur choisit de les garder.

## Chercher avec une phrase

Écris par exemple « mes Commodore d'avant 1985 qui marchent mais sans boîte », puis appuie sur Entrée ou sur « Chercher avec l'IA ».

- **Critères :** ils s'affichent au-dessus de la liste, et chacun se retire d'un clic. Les résultats viennent toujours de la base.
- **Partage du travail :** l'application lit elle-même les années et les noms de tes listes. L'IA comprend le reste, comme l'état de marche, la boîte ou le prêt.
- **Données envoyées à l'IA :** la phrase seulement.
- **Limites :** un synonyme absent de tes listes, comme « écran » pour « Moniteur », n'est pas reconnu. Si l'IA ne répond pas, la recherche par mots reste affichée.

La page « Configuration » règle Internet, l'IA, les choix proposés et l'emplacement des fichiers.

## Changer de langue

L'interface existe en français et en anglais. Au départ, elle suit la langue de l'ordinateur, et le français s'affiche si cette langue n'est pas traduite. Le choix se fait dans « Configuration », « Général », et s'applique au lancement suivant.

Les fiches et les choix des listes ne sont pas traduits. Une nouvelle base reçoit ses listes de départ dans la langue affichée. Un tableau CSV écrit dans l'autre langue peut être importé.

## Installer

Chaque [release](https://github.com/grmic/RetroDeepInventory/releases) contient une version prête à l'emploi, sans .NET à installer. `SHA256SUMS.txt` permet de contrôler les fichiers.

| Système | Fichier | Lancement |
| --- | --- | --- |
| macOS 14 ou plus, Apple Silicon | `osx-arm64.dmg` | Glisser l'application dans « Applications » |
| Windows, 64 bits | `win-x64-installeur.exe` | Suivre l'installeur, sans droits d'administrateur |
| Windows, sans installation | `win-x64.zip` | Extraire, puis ouvrir `RetroDeepInventory.exe` |
| Debian ou Ubuntu, 64 bits | `linux-x64.deb` | `sudo apt install ./le-fichier.deb` |
| Autre Linux, 64 bits | `linux-x64.tar.gz` | Extraire, puis lancer `RetroDeepInventory/RetroDeepInventory` |

Une nouvelle version s'installe par-dessus l'ancienne. Désinstaller le logiciel ne supprime pas la collection.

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

Wikipédia reçoit seulement le nom et le fabricant de l'objet. Pour remplir une fiche, l'IA choisie reçoit en plus les choix proposés.

## Organisation du code

| Projet | Rôle | Peut dépendre de |
| --- | --- | --- |
| `Domain` | Règles de la collection | rien |
| `Application` | Cas d'usage, interfaces des modules | `Domain` |
| `Data.Sqlite` | Base de données | `Application` |
| `Files` | Photos, documents et fichiers de modèles | `Application` |
| `Online` | Mise à jour, Wikipédia, LM Studio, Ollama et téléchargement des modèles | `Application` |
| `EmbeddedAi` | IA intégrée, avec LLamaSharp et llama.cpp | `Application` |
| `Pdf` | Fiche en PDF, dessinée avec Skia | `Application` |
| `UI` | Écrans Avalonia, partagés avec la future version Web | `Application` |
| `Desktop` | Assemble les modules, lance l'application | tous |

`Architecture.Tests` vérifie ces dépendances à chaque compilation automatique.

## Développer

```sh
dotnet test
```

- **Textes :** aucun texte dans les écrans. Tout est dans `src/RetroDeepInventory.Presentation/Localization/Strings.resx`. L'anglais est dans `Strings.en.resx`. Une langue s'ajoute avec un fichier `Strings.xx.resx`, son code dans `AppLanguage.cs`, son nom dans `SettingsViewModel.cs` et ses listes dans `StarterLists.cs`. Les tests signalent les traductions manquantes.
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
