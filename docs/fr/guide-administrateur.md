# Guide technique de l'administrateur

[English](../en/administrator-guide.md) · [Guide de l'utilisateur](guide-utilisateur.md) · [Accueil](../../README.md)

Ce guide s'adresse à la personne qui installe RetroDeepInventory, ouvre l'accès web, crée les comptes et protège les données.

- [Installer](#installer)
- [Lancer les commandes](#lancer-les-commandes)
- [Fichiers et dossiers](#fichiers-et-dossiers)
- [Ouvrir l'accès web](#ouvrir-laccès-web)
- [Comptes et rôles](#comptes-et-rôles)
- [Certificat HTTPS](#certificat-https)
- [Configurer depuis le navigateur](#configurer-depuis-le-navigateur)
- [Sauvegarder](#sauvegarder)
- [Revenir à une sauvegarde](#revenir-à-une-sauvegarde)
- [Changer d'ordinateur](#changer-dordinateur)
- [Journaux](#journaux)
- [Choisir une IA](#choisir-une-ia)
- [Sécurité et connexions sortantes](#sécurité-et-connexions-sortantes)
- [Mettre à jour et désinstaller](#mettre-à-jour-et-désinstaller)
- [Dépannage](#dépannage)

## Installer

Chaque [release](https://github.com/grmic/RetroDeepInventory/releases) contient des fichiers prêts à l'emploi, sans .NET à installer.

| Système | Fichier | Installation |
|---|---|---|
| macOS 14 ou plus, Apple Silicon | `osx-arm64.dmg` | Glisser l'application dans « Applications » |
| Windows, 64 bits | `win-x64-installeur.exe` | Suivre l'installeur, sans droits d'administrateur |
| Windows, sans installation | `win-x64.zip` | Extraire, puis ouvrir `RetroDeepInventory.exe` |
| Debian ou Ubuntu, 64 bits | `linux-x64.deb` | `sudo apt install ./le-fichier.deb` |
| Autre Linux, 64 bits | `linux-x64.tar.gz` | Extraire, puis lancer `RetroDeepInventory/RetroDeepInventory` |

Contrôle le fichier avec `SHA256SUMS.txt`, joint à la release : `shasum -a 256 le-fichier` sur macOS, `sha256sum le-fichier` sous Linux, `Get-FileHash le-fichier` dans PowerShell.

Les fichiers ne sont pas signés par un compte développeur, donc le système affiche un avertissement au premier lancement :

- **macOS** : après un premier essai, ouvre Réglages Système > Confidentialité et sécurité, puis « Ouvrir quand même ».
- **Windows** : « Informations complémentaires », puis « Exécuter quand même ».

## Lancer les commandes

Sans argument, le programme ouvre la fenêtre. Avec un argument, il travaille dans le terminal. Les mots des commandes sont en anglais, quelle que soit la langue du logiciel.

| Système | Programme à utiliser dans le terminal |
|---|---|
| macOS | `/Applications/RetroDeepInventory.app/Contents/MacOS/RetroDeepInventory` |
| Windows | `RetroDeepInventory.com`, dans le dossier d'installation |
| Linux, paquet `.deb` | `retrodeepinventory` |
| Code source | `dotnet run --project src/RetroDeepInventory.Desktop --` |

Dans la suite, remplace `RetroDeepInventory` par le programme de ton système.

| Commande | Effet |
|---|---|
| `server` | Démarre le serveur web. `Ctrl+C` l'arrête |
| `server --port 9443` | Utilise un autre port que celui de la configuration |
| `server --local` | Refuse les autres appareils du réseau |
| `user list` | Affiche les comptes |
| `user roles` | Affiche les rôles et leurs droits |
| `user add NAME --role ROLE` | Crée un compte |
| `user password NAME` | Change un mot de passe, et débloque le compte |
| `user delete NAME` | Supprime un compte |
| `help` | Affiche l'aide |

`ROLE` vaut `administration`, `reader`, `reader-ai`, ou le nom d'un rôle créé, entre guillemets s'il contient un espace. Le mot de passe est demandé, jamais donné en argument : il resterait dans l'historique du terminal.

Codes de sortie : `0` réussite, `1` échec, `2` commande mal écrite ou rôle inconnu.

## Fichiers et dossiers

Les données sont dans un dossier `RetroDeepInventory` :

| Système | Emplacement |
|---|---|
| macOS | `~/Library/Application Support/RetroDeepInventory` |
| Windows | `%LOCALAPPDATA%\RetroDeepInventory` |
| Linux | `~/.local/share/RetroDeepInventory` |

La variable d'environnement `RETRODEEPINVENTORY_DATA` choisit un autre dossier, par exemple pour un essai.

| Fichier ou dossier | Contenu |
|---|---|
| `collection.db` | La collection, dans une base SQLite. `-wal` et `-shm`, s'ils existent, en font partie |
| `fichiers/` | Photos et documents |
| `modeles/` | Modèles de l'IA intégrée |
| `reglages.json` | Réglages de cet ordinateur |
| `emplacements.json` | Chemins des collections, des fichiers et des sauvegardes |
| `serveur/` | Comptes (`utilisateurs.db`) et certificat. **À garder secret** |
| `journaux/` | Journaux |
| `*.auto-*.zip`, `*.comptes`, `*.sauvegarde.db` | Sauvegardes |

« Configuration », « Fichiers » crée ou ouvre une autre base, et change l'emplacement de la base, des photos et des sauvegardes. Le logiciel copie les fichiers et laisse les originaux en place.

- Ne mets pas la base dans un dossier synchronisé (iCloud, Dropbox) : une synchronisation pendant l'écriture peut l'abîmer.
- Pour copier `collection.db` à la main, ferme d'abord le logiciel et le serveur.

## Ouvrir l'accès web

![Configuration du serveur](../images/server.fr.png)

Le serveur n'accepte que HTTPS, et demande un compte pour tout. Le logiciel lui-même reste sans mot de passe : la session de l'ordinateur le protège.

**Avec la fenêtre** : « Configuration », « Serveur ». Crée un compte Administration, note son mot de passe provisoire, puis clique sur « Démarrer ». « Démarrer le serveur avec le logiciel » le relance à chaque ouverture. Le serveur s'arrête quand le logiciel se ferme.

**Sans fenêtre** :

```bash
RetroDeepInventory user add Alice --role administration
RetroDeepInventory server
```

Le programme affiche les adresses à ouvrir, comme `https://mon-ordinateur:8443/`. Sur un Mac, essaie aussi le nom avec `.local`.

- **Réseau** : le serveur écoute sur toutes les cartes réseau (`0.0.0.0`), port 8443. Un changement de port dans la configuration s'applique au prochain démarrage du serveur. Un port inférieur à 1024 est souvent refusé par le système.
- **Pare-feu** : autorise le port TCP choisi pour le réseau local. Avec `ufw` sous Ubuntu : `sudo ufw allow 8443/tcp`.
- **Internet** : ce serveur est conçu pour le réseau local. N'ouvre pas son port sur ta box. Pour un accès de l'extérieur, passe par un VPN.
- **Veille** : sous macOS et Windows, le serveur empêche la veille automatique de l'ordinateur tant qu'il fonctionne. L'écran peut s'éteindre. Fermer un portable ou choisir « Suspendre l'activité » le met quand même en veille, et le serveur ne répond plus. Sur batterie, l'ordinateur se décharge donc plus vite : décoche « Empêcher la veille de cet ordinateur… » si tu préfères. Sous Linux, règle la veille dans les paramètres du système.
- **Démarrage avec l'ordinateur** : cette version n'installe pas de service. Ajoute le logiciel aux applications ouvertes à la connexion, avec « Démarrer le serveur avec le logiciel ».

Le logiciel et une commande `server` peuvent utiliser la même collection. Arrête cependant cette commande avant d'importer, d'ouvrir ou de déplacer une base dans le logiciel.

## Comptes et rôles

| Droit | Consultation (`reader`) | Lecteur et utilisateur IA (`reader-ai`) | Administration (`administration`) |
|---|---|---|---|
| Lire la collection | oui | oui | oui |
| Exporter les listes et les fiches | oui | oui | oui |
| Chercher avec une phrase et l'IA | oui | oui | oui |
| Discuter avec l'IA | non | oui | oui |
| Créer et modifier les fiches et les photos | non | non | oui |
| Supprimer des fiches | non | non | oui |
| Remplir une fiche avec l'IA ou via Internet | non | non | oui |
| Voir les données personnelles | non | non | oui |
| Gérer la configuration, les comptes et les rôles | non | non | oui |

- **Données personnelles** : prix, propriétaires, vendeurs, acheteurs, emprunteurs, emplacements, numéros de série, notes, pannes, prêts et documents, et toute fiche marquée « Fiche personnelle ». « Montrer ou cacher les données personnelles » règle un seul compte.
- **Créer un rôle** : « Configuration », « Rôles » dans le navigateur, ou la partie « Rôles » de « Serveur » dans le logiciel. Supprimer ou remplir donne aussi le droit de modifier, et modifier donne celui de voir les données personnelles. Un changement agit tout de suite.
- **Administration** est fixe : lui seul gère la configuration, les comptes et les rôles. Il reste toujours au moins un compte Administration actif.
- **Mot de passe** : de 12 à 200 caractères, et les plus courants sont refusés. Un compte créé dans une page reçoit un mot de passe provisoire, à remplacer à la première connexion.
- **Départ d'une personne** : « Désactiver ou réactiver » ferme ses connexions tout de suite et garde le compte.

## Certificat HTTPS

Au premier démarrage, le serveur crée un certificat valable 800 jours pour le nom et les adresses de l'ordinateur. Il en crée un nouveau, au démarrage, quand il reste moins de 30 jours. Le navigateur ne connaît pas ce certificat, donc il affiche un avertissement à la première visite.

Pour l'éviter, installe ton certificat dans « Configuration », « Serveur », « Installer mon certificat… », dans le logiciel :

- formats `.pfx`, `.p12` ou `.pem`, avec la clé privée ;
- un `.pem` contient le certificat, puis ceux de l'autorité, puis la clé.

Pour réunir des fichiers séparés :

```bash
openssl pkcs12 -export -in fullchain.pem -inkey privkey.pem -out certificat.pfx
```

Redémarre le serveur après l'installation. Ton certificat n'est pas renouvelé par le logiciel : installe le nouveau avant sa date de fin.

Si l'adresse IP de l'ordinateur a changé, le certificat du logiciel ne la contient pas. Utilise le nom de l'ordinateur, ou arrête le serveur, supprime `serveur/certificat.pfx`, puis redémarre-le pour en créer un autre.

## Configurer depuis le navigateur

Un compte Administration trouve « Configuration » dans le menu : langue du logiciel, Internet, port du serveur, IA, choix proposés, sauvegarde, comptes, rôles et journaux.

Pour la sécurité, ces actions se font seulement dans le logiciel, sur l'ordinateur du serveur : changer les emplacements des fichiers, installer un certificat, télécharger un modèle d'IA, importer ou exporter la base entière, importer ou exporter les comptes.

## Sauvegarder

« Configuration », « Sauvegarde » règle les sauvegardes automatiques. Elles se font tant que le logiciel ou la commande `server` fonctionne, et seulement si la collection a changé.

| Réglage | Au départ |
|---|---|
| Fréquence | Chaque jour |
| Versions gardées | 10 (100 au plus) |
| Photos et documents | **Non copiés** |
| Dossier | Celui de la base |

Trois réglages à revoir après l'installation :

1. Coche « Sauvegarder aussi les photos et documents ».
2. Choisis un dossier sur un autre disque : une sauvegarde sur le même disque ne protège pas d'une panne.
3. Garde de temps en temps une copie ailleurs, faite avec « Export et import », « Base de données » et chiffrée par un mot de passe.

Les comptes et les rôles sont copiés dans un fichier `.comptes` à part. Il ne contient aucun mot de passe lisible, mais garde-le secret. Une copie `.sauvegarde.db` est aussi faite avant chaque import et chaque mise à jour de la base. Elle ne compte pas dans le nombre de versions.

Les sauvegardes ne sont pas chiffrées. Protège leur dossier, ou chiffre le disque.

## Revenir à une sauvegarde

1. Arrête la commande `server` si elle fonctionne.
2. Dans le logiciel, ouvre « Export et import », « Base de données », « Choisir un fichier… », puis prends le fichier `.zip` voulu.
3. Le fichier est vérifié à part. Lis le nombre de fiches, puis clique sur « Remplacer ma collection ». L'ancienne base est gardée.

Une sauvegarde faite sans les photos rend les fiches sans leurs photos ni leurs documents.

Pour les comptes : « Configuration », « Serveur », « Importer des comptes… ». Le fichier remplace tous les comptes, et chaque personne doit se reconnecter.

## Changer d'ordinateur

1. Sur l'ancien ordinateur, exporte la base avec « Tout garder (sauvegarde) » et un mot de passe. Garde aussi les conversations avec l'IA si tu y tiens : elles sont exclues au départ. Exporte les comptes dans « Configuration », « Serveur ».
2. Installe le logiciel sur le nouvel ordinateur, importe la base, puis les comptes.
3. Refais les réglages, le certificat et le choix du modèle d'IA : ils sont propres à chaque ordinateur.
4. Si le nom de l'ordinateur change, réimprime les étiquettes avec code QR.

## Journaux

![Journaux](../images/logs.fr.png)

| Journal | Fichier | Contenu |
|---|---|---|
| Audit, toujours actif | `audit-AAAA-MM.jsonl` | Fiches, listes, exportations, sauvegardes, comptes, réglages et connexions, avec l'auteur et l'appareil |
| Accès, à activer | `acces-AAAA-MM-JJ.log` | Chaque demande reçue par le serveur : date, adresse IP, compte, page, code de réponse, durée et navigateur |
| Logiciel | `logiciel-AAAA-MM-JJ.log` | Messages techniques, selon le niveau choisi |

« Configuration », « Journaux » règle l'accès, le niveau de détail et la durée : 1, 3 ou 12 mois, ou toujours. Au départ, les journaux sont gardés 12 mois, et celui du logiciel note les erreurs et les avertissements. Un changement agit tout de suite. Le niveau « Tout, pour chercher une panne » est très bavard : garde-le pour chercher une panne.

- Pour une fiche modifiée, l'audit donne les champs changés, jamais leurs valeurs.
- Le journal d'accès ne contient pas les mots cherchés. Le nom tapé dans une connexion refusée n'est noté que s'il correspond à un compte.
- Les journaux d'accès et du logiciel s'arrêtent à 50 Mo par jour chacun, pour ne pas remplir le disque.
- Un journal d'accès contient des noms et des adresses IP. Préviens les personnes qui utilisent le serveur.

L'audit a une opération JSON par ligne. Par exemple, pour lister les connexions refusées avec `jq` :

```bash
jq -c 'select(.Action == "SignInRefused") | [.At, .Target, .Device]' journaux/audit-*.jsonl
```

## Choisir une IA

« Configuration », « IA » propose :

| Moteur | À savoir |
|---|---|
| Intégrée au logiciel | Rien d'autre à installer. La page conseille un modèle selon la mémoire, le télécharge depuis Hugging Face et vérifie son empreinte. Elle utilise la puce graphique d'un Mac Silicon, et une carte graphique dédiée (NVIDIA, AMD ou Intel) sous Windows et Linux, avec le pilote Vulkan livré par le fabricant. Sinon, elle utilise le processeur |
| [LM Studio](https://lmstudio.ai) | Active son serveur local, partie Développeur. Adresse : `http://localhost:1234/v1` |
| [Ollama](https://ollama.com) | Adresse : `http://localhost:11434/v1` |
| Autre adresse | Un serveur compatible avec l'API d'OpenAI, sans clé, par exemple LM Studio sur un autre ordinateur |

Un modèle de 7 milliards de paramètres ou plus remplit mieux les fiches. L'IA intégrée recommande 8 Go de mémoire pour son petit modèle et 16 Go pour le grand. Elle reconnaît aussi les fichiers GGUF placés dans son dossier de modèles et ses sous-dossiers : tu peux donc choisir le dossier des modèles de LM Studio. Elle libère la mémoire après cinq minutes sans question.

**Carte graphique.** Le logiciel place dans la mémoire de la carte autant de couches du modèle qu'elle peut en contenir, et le processeur calcule le reste. Si un pilote défaillant ferme le logiciel, « Utiliser la carte graphique » se décoche à la question suivante. Mets le pilote à jour, puis coche de nouveau la case. Sous cette case, la page indique la carte utilisée au dernier chargement et le nombre de couches qu'elle a reçues. Un autre logiciel d'IA ouvert occupe aussi la mémoire de la carte. Au niveau « Informations en plus », le journal du logiciel note le nombre de couches placées sur la carte.

**Photos.** « Envoyer la photo à l'IA pour remplir une fiche » est désactivé au départ. Il faut un modèle qui lit les images, signalé par « Vision » dans LM Studio et Ollama. Sinon, le logiciel le dit et continue avec le texte seul. La photo est réduite à 1 280 points et perd ses informations cachées, comme le lieu. Elle part seulement vers le serveur d'IA choisi. L'IA intégrée ne lit pas encore les images.

**Recherche sur Internet.** Sans clé, l'IA lit seulement Wikipédia. Pour qu'elle cherche ailleurs quand Wikipédia ne suffit pas :

1. Autorise Internet dans « Configuration », « Général ».
2. Crée un compte gratuit sur [Tavily](https://app.tavily.com) et copie ta clé.
3. Colle-la dans « Configuration », « IA », « Clé Tavily », lis l'avertissement et coche la case, puis clique sur « Vérifier et enregistrer ».

Tavily reçoit le nom de l'objet et des mots de la question. Préviens les personnes qui utilisent l'IA de ne rien écrire de privé dans leurs questions. Le même rappel s'affiche dans chaque discussion.

L'IA cherche quand il lui manque un fait, quand on le lui demande, et toujours pour du BASIC ou de l'assembleur, car chaque machine a ses propres commandes. Une recherche utilise un crédit. Si la réponse reste incomplète, l'IA fait une seconde recherche, plus poussée, qui en utilise deux : une question difficile coûte donc trois crédits au plus. Le compte gratuit en donne 1 000 par mois (décembre 2026), partagés entre toutes les personnes qui discutent avec l'IA, dans le logiciel et dans le navigateur. « Remplir avec l'IA » cherche aussi avec Tavily quand Wikipédia n'a pas d'article sur l'objet, pour un crédit à chaque demande. La clé est gardée sans chiffrement dans `reglages.json`, sur cet ordinateur. Elle n'est plus jamais affichée, et n'entre ni dans les journaux, ni dans les exportations, ni dans les sauvegardes. Tavily lit les pages lui-même : le logiciel ne se connecte pas aux sites trouvés.

**Prompts.** « Configuration », « IA » contient aussi les six textes que le logiciel donne à l'IA : répondre à une question, vérifier le sujet d'une question, chercher dans un article, décider de chercher sur Internet, remplir une fiche et chercher avec une phrase. Change un texte puis enregistre : il sert dès la demande suivante, dans le logiciel et dans le navigateur. « Revenir au texte d'origine » annule tes changements. Garde les mots entre accolades, comme `{themes}` : le logiciel les remplace. Il ajoute toujours lui-même la fiche, l'article et la règle qui empêche leur contenu de donner des ordres à l'IA. Un texte modifié ne suit plus les améliorations des versions suivantes. Le journal d'audit note le changement, sans le texte.

Vers une autre machine en `http://`, les demandes ne sont pas chiffrées : reste sur un réseau de confiance.

## Sécurité et connexions sortantes

| Protection | Détail |
|---|---|
| Transport | HTTPS seulement, HTTP est refusé |
| Mots de passe | PBKDF2-SHA512, 300 000 tours et un sel par compte. Aucun mot de passe par défaut |
| Essais répétés | Après 5 échecs, le compte attend 1 minute, puis le double à chaque échec, jusqu'à 1 heure. Au plus 10 connexions par minute et par adresse |
| Sessions | 12 heures sans activité au plus. L'arrêt du serveur les ferme toutes |
| Fichiers ajoutés | Types en liste fermée, contenu vérifié |
| Bases importées | Vérifiées, puis recopiées dans une base neuve |
| Exports chiffrés | AES-256-GCM, clé dérivée par PBKDF2-SHA512 |

La base, les photos et les sauvegardes ne sont pas chiffrées sur le disque. Active le chiffrement du système (FileVault, BitLocker, LUKS) si l'ordinateur peut être volé.

Le logiciel n'envoie aucune statistique. Il contacte Internet seulement à la demande :

| Adresse | Quand |
|---|---|
| `fr.wikipedia.org`, `en.wikipedia.org` | Remplir une fiche ou discuter, si Internet est autorisé |
| `api.tavily.com` | Vérifier la clé, ou chercher ailleurs pendant une discussion ou pour remplir une fiche avec l'IA, si Internet est autorisé et une clé enregistrée |
| `huggingface.co` et ses serveurs de fichiers | Télécharger un modèle, si Internet est autorisé |
| `api.github.com` | « Rechercher une mise à jour » |

## Mettre à jour et désinstaller

1. Ferme le logiciel et arrête le serveur.
2. Installe la nouvelle version par-dessus l'ancienne.
3. Ouvre le logiciel. Si la base doit évoluer, une copie `.sauvegarde.db` est faite avant.

Une version plus ancienne ne peut pas lire une base déjà mise à jour. Pour revenir en arrière, réinstalle l'ancienne version, puis importe une sauvegarde faite avant la mise à jour.

Désinstaller le logiciel ne supprime pas la collection. Pour tout effacer, supprime aussi le [dossier des données](#fichiers-et-dossiers), après avoir vérifié que tu n'en as plus besoin.

## Dépannage

| Problème | Solution |
|---|---|
| « Crée d'abord un compte Administration » | `user add NAME --role administration` |
| « Un autre programme utilise déjà ce port » | Le serveur fonctionne peut-être déjà, dans le logiciel ou un terminal. Sinon, change de port |
| Un téléphone n'atteint pas le serveur | Même réseau Wi-Fi ? Pare-feu ouvert ? Adresse en `https://` avec le port ? Serveur lancé sans `--local` ? Un réseau « invité » isole souvent les appareils |
| Le serveur ne répond plus, puis revient quand on touche à l'ordinateur | L'ordinateur s'est mis en veille. Vérifie « Empêcher la veille de cet ordinateur… », puis redémarre le serveur |
| « Cette page a expiré » dans le navigateur | Le serveur a redémarré depuis l'ouverture de la page. Ouvre-la de nouveau et connecte-toi |
| Mot de passe d'administrateur perdu | Sur l'ordinateur du serveur : `user password NAME` |
| Compte bloqué après des échecs | Attendre, ou `user password NAME` |
| « La base est introuvable » | Rebrancher son disque, ou ouvrir une autre base |
| Le certificat installé est illisible | « Revenir au certificat du logiciel », ou installer de nouveau le tien |
| L'IA ne répond pas | Démarrer LM Studio ou Ollama, puis « Chercher les modèles » |
| La sauvegarde a échoué | Vérifier le dossier, les droits et l'espace libre |

Pour une autre erreur, choisis le niveau « Tout, pour chercher une panne », refais l'opération et lis le journal du logiciel. Si tu [signales le problème](https://github.com/grmic/RetroDeepInventory/issues), retire d'abord les noms, les adresses et les chemins personnels : les signalements sont publics.
