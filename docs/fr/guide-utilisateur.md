# Guide de l'utilisateur

[English](../en/user-guide.md) · [Guide de l'administrateur](guide-administrateur.md) · [Accueil](../../README.md)

RetroDeepInventory garde l'inventaire de ta collection d'ordinateurs rétro : machines, périphériques, logiciels, ouvrages, photos, documents et prix. Tout reste sur ton ordinateur. Ce guide explique l'usage de tous les jours. L'installation, le serveur web, les comptes et les sauvegardes sont détaillés dans le [guide de l'administrateur](guide-administrateur.md).

- [Premiers pas](#premiers-pas)
- [Tableau de bord](#tableau-de-bord)
- [Remplir une fiche](#remplir-une-fiche)
- [Retrouver un objet](#retrouver-un-objet)
- [Suivre la vie d'un objet](#suivre-la-vie-dun-objet)
- [Se faire aider par l'IA](#se-faire-aider-par-lia)
- [Exporter et importer](#exporter-et-importer)
- [Imprimer des étiquettes](#imprimer-des-étiquettes)
- [Utiliser un navigateur, un téléphone ou une tablette](#utiliser-un-navigateur-un-téléphone-ou-une-tablette)
- [Changer de langue](#changer-de-langue)
- [Questions fréquentes](#questions-fréquentes)

## Premiers pas

1. [Installe le logiciel](guide-administrateur.md#installer), puis ouvre-le. Une collection vide est créée.
2. Ouvre « Machines », « Périphériques », « Logiciels » ou « Ouvrages », puis clique sur « Ajouter ».
3. Écris au moins un nom, puis clique sur « Enregistrer ». Tout le reste est facultatif et peut attendre.

Tes données sont sauvegardées une fois par jour quand elles ont changé. **Les photos et documents ne sont pas dans cette sauvegarde au départ** : coche « Sauvegarder aussi les photos et documents » dans « Configuration », « Sauvegarde » si tu veux les protéger aussi.

## Tableau de bord

![Tableau de bord](../images/dashboard.fr.png)

Il s'ouvre au démarrage et montre :

- le nombre de machines, de périphériques, de logiciels et d'ouvrages ;
- la valeur estimée et le prix payé, monnaie par monnaie ;
- les prêts en cours, les pannes et les entretiens des 30 prochains jours, avec les retards en tête.

Un clic ouvre la fiche. Les objets vendus ne sont pas comptés.

## Remplir une fiche

![Fiche d'une machine](../images/record.fr.png)

Les listes déroulantes proposent des choix, mais tu peux toujours écrire autre chose. Si une valeur n'existe pas encore, « Créer et enregistrer » l'ajoute à la liste. Pour renommer ou supprimer un choix, ouvre « Configuration », « Choix proposés ». Un choix utilisé dans une fiche ne peut pas être supprimé.

| Partie | Ce que tu y mets |
|---|---|
| Modèle | Nom, fabricant, référence écrite sur l'objet ou sa boîte, machine (Commodore, MSX, Atari…), catégorie, année |
| Fiche technique | Processeur, mémoire, affichage, son, ports et autres caractéristiques |
| Dates de la fiche | Date de saisie et date de mise à jour. Le logiciel les remplit à l'enregistrement, et tu peux les changer |
| Ton exemplaire | Fonctionnement, état, boîte et mode d'emploi d'origine avec leur état, clavier, carte graphique et système d'exploitation d'une machine, rareté (Non, Oui, Rare, Très rare, Introuvable), numéro de série, emplacement, propriétaire |
| Stockage | Pour une machine ou un périphérique : ses disques et lecteurs, un par ligne, avec le type, l'interface et la capacité. Par exemple un disque dur IDE de 120 Go et un disque dur SCSI de 50 Go |
| Pile et alimentation | Pour une machine ou un périphérique : type de pile ou de batterie, nombre de piles, et le chargeur ou l'alimentation avec sa tension, son connecteur et sa référence. Coche « Disponible » si tu l'as |
| Accessoires et câbles | Ce qui va avec l'objet, sa fonction, et ce qui manque |
| Achat et prix estimé | Prix payé, vendeur, et tes estimations. Des boutons ouvrent une recherche de prix dans ton navigateur |
| Photos et documents | Photos, factures, manuels |

La fiche technique est commune à tous les exemplaires du même modèle. Si tu as deux Commodore 64, crée deux fiches de même nom et de même fabricant : chacune garde son état, ses photos et son prix.

Pour aller plus vite, ouvre la première fiche et clique sur « Dupliquer » : une nouvelle fiche s'ouvre, déjà remplie. Elle n'est ajoutée à la collection que si tu l'enregistres. Le numéro de série, l'achat, les pannes, les entretiens, les prêts, la vente, les photos et les documents ne sont pas repris, car ils appartiennent au premier objet.

**Périphériques.** Indique le type, le connecteur et les machines ou modèles compatibles. La fiche d'une machine montre ensuite les périphériques et logiciels compatibles de ta collection.

**Logiciels.** Indique la plate-forme (MSX, Amiga…), le type, le genre et le support, avec le nombre, le format et la capacité. Une cartouche MSX peut aussi avoir une puce sonore SCC ou être une MegaROM. « Copie originale » se règle sur Oui ou Non : Oui pour un exemplaire de l'éditeur, Non pour une copie faite ensuite. Le même nom peut exister sur plusieurs plates-formes. Dans « Compatible avec », chaque ligne peut préciser le système d'exploitation nécessaire (MS-DOS, Windows 98, MSX-DOS…), avec ou sans machine. Ce choix vient de la liste « Systèmes d'exploitation », dans « Configuration » puis « Choix proposés », qui sert aussi aux fiches des machines.

**Ouvrages.** Livres, manuels, fiches techniques, magazines, posters, catalogues, schémas : indique le titre, l'éditeur, le type, le numéro ou l'édition, les auteurs, l'ISBN ou la référence, les pages, les dimensions, le format (papier ou numérique) et les langues. « Complet » se règle sur Oui ou Non, avec ce qui manque. L'état ne s'affiche pas pour un ouvrage numérique. Deux numéros d'un même magazine sont deux ouvrages différents. Si tu as le livre papier et son PDF, fais une seule fiche et joins le PDF. Avec « Machines concernées », la fiche de la machine montre l'ouvrage (dans le logiciel, pas dans le navigateur). « Remplir avec l'IA » et « Remplir via Internet » n'existent pas pour les ouvrages.

**Photos et documents.** Une photo peut être en JPEG, PNG, WebP ou HEIC (iPhone), jusqu'à 50 Mo. Une photo HEIC est convertie en JPEG, sans le lieu de prise de vue, et l'original n'est pas gardé. Un document peut être en PDF, EPUB, texte, Markdown, CSV, RTF, Word, Excel, LibreOffice ou image, jusqu'à 500 Mo. Choisis la photo principale : elle s'affiche dans les listes et les exportations. Un clic sur une vignette montre la photo en grand, avant même d'enregistrer la fiche dans le logiciel ; Échap ou un autre clic la referme.

## Retrouver un objet

![Vue Liste](../images/list.fr.png)

- **Par mots** : écris dans « Rechercher ». La liste se réduit pendant la saisie.
- **Vue « Fiches » ou « Liste »** : dans la vue « Liste », « Colonnes… » choisit ce qui s'affiche. Coche « Photo » pour voir la photo principale de chaque objet dans la première colonne, et clique sur une photo pour la voir en grand (dans le logiciel, la touche Espace montre celle de la ligne choisie). Clique sur un titre pour trier, fais glisser son bord pour changer la largeur, ou le titre pour déplacer la colonne. Pour modifier un objet, choisis sa ligne puis « Modifier », ou double-clique dessus : sa fiche s'ouvre à côté de la liste et suit la ligne choisie. « Fermer la fiche » rend toute la place à la liste.
- **Objets vendus** : ils sont cachés. Coche « Afficher aussi les objets vendus » pour les voir.
- **Par phrase** : avec une IA choisie, écris par exemple « mes Commodore d'avant 1985 qui marchent mais sans boîte », puis clique sur « Chercher avec l'IA ». Les critères compris s'affichent, et chacun se retire d'un clic. Les résultats viennent toujours de ta collection. Un synonyme absent de tes listes, comme « écran » pour « Moniteur », n'est pas reconnu.

### Écrire une requête

Une recherche qui commence par « ? » est une requête. Elle est exacte et n'utilise pas l'IA. Par exemple, les MSX sans prix estimé :

```
? machine:MSX et pas prixestimé
```

Pendant la saisie, une liste propose les champs, puis les valeurs de ta collection. Les flèches choisissent, Tab ou Entrée écrit, Échap ferme. Le bouton « ? » du champ de recherche montre des exemples à essayer et tous les champs. Dans le navigateur, c'est « Aide des requêtes », et il n'y a pas de propositions pendant la saisie.

| Écriture | Sens | Exemple |
| --- | --- | --- |
| `champ:valeur` | contient ce texte, ou est égal à ce nombre, cette date ou ce choix | `fabricant:texas` |
| `champ=valeur`, `champ!=valeur` | est exactement, n'est pas (un champ vide compte comme différent) | `machine=MSX` |
| `<` `>` `<=` `>=` | compare un nombre, une date ou la rareté | `année<1985`, `rareté>=rare` |
| `champ` | est rempli, ou vaut « oui » | `boîte`, `panne` |
| `pas champ` | est vide, ou ne vaut pas « oui » | `pas photo` |
| `et`, `ou`, `( )` | combine. Sans mot, c'est « et ». « et » passe avant « ou » | `boîte et (machine:MSX ou machine:Atari)` |
| `tri:champ+`, `tri:champ-` | trie en montant ou en descendant, à la fin de la requête. Les fiches sans valeur viennent en dernier | `machine:MSX tri:année-` |
| `\| mots` | cherche aussi des mots dans toute la fiche | `? machine:MSX \| konami` |

- Mets une valeur de plusieurs mots entre guillemets : `fabricant:"Texas Instruments"`.
- Les majuscules et les accents ne comptent pas.
- Une date s'écrit `1985`, `1985-06`, `1985-06-24` ou `24.6.1985`.
- « machine » trouve aussi la plate-forme d'un logiciel et les machines compatibles.
- « prixestimé » compare le minimum et le maximum de la dernière estimation : un des deux suffit. Les monnaies ne sont pas converties.
- « panne » ne compte que les pannes pas encore réparées.
- Un champ de vente, comme `vendu`, montre aussi les objets vendus.
- **Langue** : les mots suivent la langue de l'interface. L'anglais est toujours accepté : `? machine:MSX and not estimate` marche aussi en français. Dans le navigateur, un favori s'affiche dans la langue de la personne qui l'ouvre.

### Garder une requête

Le bouton « ★ » du champ de recherche ouvre « Mes requêtes » :

1. Écris ta requête, puis clique sur « ★ ».
2. Donne-lui un nom et clique sur « Enregistrer la requête affichée ».
3. Pour la relancer, clique sur « ★ », puis sur son nom.

- Un nom déjà utilisé remplace l'ancienne requête.
- La liste est la même pour les machines, les périphériques, les logiciels et les ouvrages. Une requête qui ne convient pas à la page ouverte est grisée, et son info-bulle dit pourquoi.
- Les requêtes sont gardées dans ta collection, donc aussi dans ses sauvegardes. Elles changent de langue avec l'interface.
- L'export de la base les retire dès que tu retires ou rends anonymes des données personnelles, car une requête peut citer un nom ou un lieu. Seules les conversations avec l'IA ne comptent pas.
- **Dans le navigateur** : « Mes requêtes » est au-dessus de la liste. Il faut le droit de modifier les fiches pour en ajouter ou en supprimer. Un compte qui ne voit pas les données personnelles ne voit pas les requêtes qui en citent, ni celles avec des mots libres après « | ».

## Suivre la vie d'un objet

- **Panne** : « Décrire une panne » garde la date, le problème, les essais déjà faits et la solution. Coche « Réparée » quand c'est réglé.
- **Entretien** : note un travail à faire, comme retirer une pile, avec une date. À cette date, « Entretien à faire » apparaît au-dessus de la liste. Sans date, le travail est à faire tout de suite.
- **Prêt** : note à qui, pourquoi, les dates, et l'état avant et après. Garde les prêts terminés : ils forment l'historique de l'objet.
- **Vente** : coche « Cet objet est vendu », puis note la date, le prix, les frais et l'acheteur. La fiche reste dans la collection, avec les objets vendus.

## Se faire aider par l'IA

L'IA et Internet sont facultatifs. L'IA se choisit une fois dans [« Configuration », « IA »](guide-administrateur.md#choisir-une-ia).

- **Remplir via Internet** lit un article de Wikipédia et propose des valeurs. Internet est désactivé au départ : le logiciel te demande ton accord la première fois.
- **Remplir avec l'IA** interroge le modèle choisi. Si Internet est autorisé, l'IA lit d'abord l'article de Wikipédia. S'il n'y en a pas et qu'une clé de recherche est enregistrée, elle lit des pages trouvées avec Tavily, affichées sous le message. Sinon, elle répond de mémoire et se trompe plus souvent. De mémoire, elle remplit seulement les champs vides, et ne propose rien si elle connaît mal l'objet. Pour un logiciel qu'elle connaît mal, elle propose quand même ses valeurs, mais sans les cocher. Une faute de frappe dans le nom est acceptée (« Halfe-Life » trouve « Half-Life ») si les numéros sont justes et si le nom a au moins huit caractères. Remplis d'abord le fabricant, la machine et la catégorie : ils l'aident à reconnaître l'objet.
- **Photo lue par l'IA** : si « Envoyer la photo à l'IA » est activé dans « Configuration », « IA », « Remplir avec l'IA » lit aussi ce qui est écrit sur la photo principale. Choisis-en une autre près du bouton, par exemple le dos de la boîte, ou « Aucune photo ». Une valeur de l'article l'emporte sur celle de la photo, et celle de la photo sur la mémoire de l'IA.
- **Discuter avec l'IA** pose des questions sur une fiche enregistrée. Une question qui ne nomme aucun objet porte sur celui de la fiche ouverte. Dans une panne, « Demander l'aide de l'IA » l'aide à en chercher la cause. L'IA écarte les sujets sans rapport avec la collection ou l'informatique. Avec Wikipédia coché, elle reçoit le début de l'article et les passages liés à ta question. Si une clé de recherche est enregistrée, coche aussi « Chercher ailleurs sur Internet si Wikipédia ne suffit pas » : l'IA cherche si l'article ou sa première réponse ne donne pas ce que tu demandes. Les pages lues s'affichent sous sa réponse, et la question envoyée à Tavily au-dessus de la zone de saisie. Pour forcer une recherche, écris « cherche sur Internet » dans ta question.

Coche seulement les valeurs que tu acceptes, puis relis la fiche et enregistre. **L'IA peut se tromper** : vérifie toujours, surtout avant d'intervenir sur un appareil ouvert.

| Fonction | Ce qui est envoyé |
|---|---|
| Remplir via Internet | À Wikipédia : le nom et le fabricant |
| Remplir avec l'IA | À l'IA : le nom, le fabricant, les valeurs techniques déjà dans la fiche et les choix proposés, et une photo réduite si son envoi est activé. À Wikipédia, si Internet est autorisé, puis à Tavily, sans article et avec une clé : le nom et le fabricant |
| Chercher avec l'IA | À l'IA : ta phrase |
| Chercher ailleurs sur Internet | À Tavily : le nom, le fabricant et la plate-forme de l'objet, avec des mots de ta question. N'écris donc rien de privé dans une question |
| Discuter avec l'IA | À l'IA : ta question, la fiche technique, les modifications, les accessoires et les pannes. Jamais les prix, les personnes, les lieux, le numéro de série ni les notes |

Avec l'IA intégrée, LM Studio ou Ollama sur ton ordinateur, ces demandes ne sortent pas de ta machine.

## Exporter et importer

| Tu veux | Fais ceci |
|---|---|
| Imprimer ou envoyer une fiche | « Exporter la fiche… », puis PDF. HTML et texte contiennent aussi la fiche entière |
| Avoir un tableau de ta collection | « Export et import », « Tableaux ». Choisis Excel, LibreOffice, CSV, HTML ou texte, puis les colonnes |
| Avoir tous les tableaux dans un seul fichier | « Tableaux », puis « Tous les tableaux » dans la liste déroulante. Excel et LibreOffice/OpenOffice ont une feuille par tableau, HTML les met à la suite |
| Donner une liste sans rien de personnel | La même chose, avec « Sans données personnelles » |
| Copier toute la collection | « Base de données », « Tout garder (sauvegarde) » |
| Partager la collection | « Base de données », « Protéger mes données (partage) ». Chaque groupe de données se garde, s'anonymise ou s'exclut |
| Ajouter beaucoup d'objets d'un coup | « Tableaux », « Enregistrer un modèle… », remplis ce CSV, puis « Choisir un CSV… » |

- **Fiche personnelle** : coche cette case en haut d'une fiche, ou sous les notes dans le navigateur, pour considérer toute la fiche comme une donnée personnelle. Elle est alors exclue des tableaux, sauf avec « Inclure les fiches personnelles ». Dans « Base de données », la ligne « Fiches personnelles » permet de les garder ou de les exclure. Un message dit combien de fiches ont été laissées de côté. Tu peux toujours exporter la fiche seule, mais pas « Sans données personnelles ». Les sauvegardes automatiques les gardent.
- La photo principale peut être dans les tableaux Excel, LibreOffice et HTML.
- Un export de la base peut être chiffré par un mot de passe d'au moins 12 caractères. **Sans ce mot de passe, personne ne peut rouvrir le fichier, pas même toi.**
- Dans la colonne « Stockage » d'un CSV, écris le type, l'interface et la capacité séparés par `>`, et les disques séparés par `|` : `Disque dur > IDE > 120 Go | Disque dur > SCSI > 50 Go`.
- Un CSV est vérifié en entier avant l'import. S'il contient une erreur, rien n'est créé et la liste des erreurs s'affiche. Importer deux fois le même fichier crée des doublons. La limite est de 20 Mo et de 10 000 lignes.
- **Importer une base remplace ta collection.** Une copie de l'ancienne est gardée dans le dossier des sauvegardes.

## Imprimer des étiquettes

Une étiquette porte le nom de l'objet, son fabricant, son année et un code QR. Un téléphone qui lit ce code ouvre la fiche dans son navigateur.

1. Ouvre « Export et import », « Étiquettes », et coche les objets. « Tous » ne prend pas les fiches personnelles : coche-les une par une.
2. Choisis Word ou LibreOffice, puis ta planche A4 : 63,5 × 33,9 mm (24 par page), 63,5 × 38,1 mm (21), 70 × 37 mm (24), 99,1 × 38,1 mm (14) ou 99,1 × 57 mm (10).
3. Si la planche est entamée, indique la première étiquette libre.
4. Vérifie l'adresse du serveur web, puis clique sur « Exporter… ».
5. Imprime à 100 %, sans « ajuster à la page ». Fais un premier essai sur du papier ordinaire.

Dans le navigateur, « Étiquettes avec code QR » fait la même chose pour les fiches affichées, sauf les fiches personnelles : demande leur étiquette depuis leur fiche.

Pour que le code fonctionne, le [serveur web](guide-administrateur.md#ouvrir-laccès-web) doit être démarré et le téléphone doit être sur le même réseau. Si l'ordinateur change de nom ou si le port change, les étiquettes déjà collées ne marchent plus.

## Utiliser un navigateur, un téléphone ou une tablette

![La collection sur un téléphone](../images/phone.fr.png)

Demande à l'administrateur l'adresse, ton nom de compte et ton mot de passe provisoire. À la première connexion, tu choisis ton propre mot de passe, d'au moins 12 caractères.

- **Avertissement du navigateur** : il est normal à la première visite si le serveur utilise le certificat créé par le logiciel. Vérifie que l'adresse est bien celle donnée par l'administrateur avant de continuer.
- **Ce que tu peux faire dépend de ton rôle** : un bouton absent est une action que ton rôle ne permet pas. Un compte de lecture ne voit ni les données personnelles, ni les fiches personnelles.
- **Exporter** télécharge les fiches affichées, avec la recherche et le tri en cours. Les fiches personnelles sont laissées de côté, sauf si tu les inclus.
- **Conversations avec l'IA** : si ton compte ne peut pas modifier les fiches, elles disparaissent à l'arrêt du serveur.
- **Fiche modifiée ailleurs** : si quelqu'un a changé la fiche depuis que tu l'as ouverte, rien n'est enregistré. Ouvre-la de nouveau pour voir les changements.
- **Dans le logiciel**, une fiche modifiée dans un navigateur apparaît en quelques secondes. Une saisie en cours reste en place. Une page déjà ouverte dans un navigateur, elle, doit être rechargée.

Après plusieurs mots de passe refusés, attends quelques minutes. Si tu l'as oublié, l'administrateur peut t'en donner un nouveau.

## Changer de langue

Ouvre « Configuration », « Général », « Langue ». Au départ, le logiciel prend la langue du système si elle est traduite, sinon le français. Un changement s'applique au lancement suivant. Dans le navigateur, le bouton « English » ou « Français » agit tout de suite. Tes fiches et les choix des listes ne sont pas traduits.

Au même endroit, « Format des dates » choisit l'écriture des dates, par exemple 31.12.2026, 31/12/2026 ou 2026-12-31. Le changement est immédiat, et vaut aussi pour les exportations. Les fichiers CSV et texte gardent toujours année-mois-jour. Dans le navigateur, chaque personne peut choisir son propre format : clique sur ton nom, en haut de la page.

## Questions fréquentes

**Un objet a disparu de la liste.** Efface la recherche et les critères, puis coche « Afficher aussi les objets vendus ».

**J'ai supprimé une fiche par erreur.** Une [sauvegarde](guide-administrateur.md#revenir-à-une-sauvegarde) peut la rendre, mais toute la collection revient alors à cette date.

**L'IA est très lente.** La première demande charge le modèle et peut prendre plusieurs minutes. Sous Windows et Linux, l'IA intégrée utilise une carte graphique qui a sa propre mémoire. Sans elle, ou si le modèle est trop gros pour elle, le processeur calcule et la réponse prend plus de temps. Vérifie que « Utiliser la carte graphique » est coché dans « Configuration », « IA », ou choisis un modèle plus petit.

**Comment savoir si une nouvelle version existe ?** « À propos », « Rechercher une mise à jour ». Rien ne s'installe tout seul.
