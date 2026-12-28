# AB9 Active Shifter — Fork communautaire

[![FR](https://img.shields.io/badge/FR-Fran%C3%A7ais-0055A4?style=flat)](README.md) [![EN](https://img.shields.io/badge/EN-English-555555?style=flat)](README_EN.md)

**Fork communautaire du plugin AB9 Active Shifter pour SimHub**, avec des améliorations orientées simulation automobile : ressenti mécanique, stabilité du retour de force, profils par véhicule, Garage illustré et nouvelles grilles de boîte.

> Projet indépendant, non affilié à MOZA, Simagic, SimHub ou vJoy. Il ne bénéficie d'aucun support officiel de ces sociétés.

## Présentation

AB9 Active Shifter transforme une base à retour de force MOZA AB9 — ou un périphérique DirectInput FFB compatible — en commande de boîte configurable. Le levier peut reproduire une boîte en H, une boîte séquentielle, un sélecteur automatique PRND ou un frein à main analogique.

Le retour de force génère les grilles, crans, résistances, butées et effets ressentis dans le levier. Les rapports sont transmis au jeu via **vJoy** ou **SimHub Control Mapper**. Le projet comprend également une sortie UDP Linux.

Le travail de ce fork vise notamment à rendre l'utilisation de l'AB9 plus convaincante pour le rallye et les voitures de course, tout en facilitant le passage d'un véhicule ou d'un simulateur à l'autre.

## Évolutions apportées par le fork

### 1. Ressenti de boîte séquentielle

Le comportement séquentiel a été retravaillé pour se rapprocher du fonctionnement d'une véritable commande séquentielle de compétition, avec comme référence de ressenti une boîte commerciale telle que la **Simagic Q1S**.

Les réglages mécaniques sont séparés afin de pouvoir affiner le comportement indépendamment :

- **Résistance avant engagement** : effort nécessaire avant que le changement de rapport soit reconnu.
- **Clic / impulsion de passage** : sensation franche au moment où le rapport est engagé.
- **Maintien dans le cran** : résistance ressentie une fois le passage effectué.
- **Butée de fin de course** : limite mécanique simulée après le déclenchement.
- **Ressort de retour** : rappel du levier vers sa position neutre.
- **Inertie** : masse ressentie pendant le déplacement, réglable séparément.

Un profil séquentiel « stiff / short » est fourni comme point de départ. Il utilise notamment un clic marqué, une butée ferme, un rappel réglable et une petite quantité d'inertie pour éviter un levier trop léger.

**À préciser :** le rapprochement avec une Q1S est un objectif de ressenti, pas une reproduction exacte de sa mécanique. Les sensations dépendent du montage, des réglages, du firmware et de la base utilisée. L'affinage des rapports et du comportement séquentiel reste un axe de développement pour les prochaines versions.

### 2. Réduction des emballements et oscillations

Des corrections ont été apportées au calcul des forces afin de limiter les oscillations qui pouvaient apparaître lorsqu'on poussait fortement le levier contre une paroi ou une butée.

Le travail comprend notamment :

- amortissement dynamique lié à la vitesse du levier ;
- amortissement appliqué uniquement lorsque le levier est en mouvement, afin de préserver la force statique lorsqu'on maintient volontairement une paroi ;
- limitation de l'énergie restituée lors du rebond contre les parois ;
- transitions plus progressives pour éviter qu'une butée ne renvoie le levier avec une force excessive ;
- protection contre les réactions instables lors des sollicitations répétées.

Le freinage dynamique est nul sous un seuil de vitesse d'environ **4 000 counts/s**. Il monte ensuite progressivement et reste plafonné : jusqu'à **25 %** sur l'axe X et **18 %** sur l'axe Y dans les limites prévues par le moteur de forces.

L'objectif est de calmer les emballements sans simplement rendre toute la boîte molle. Ces protections ne remplacent pas un réglage prudent du gain et des forces.

### 3. Interface bilingue français / anglais

L'interface du plugin propose désormais :

- **English** ;
- **Français**.

La localisation couvre les pages de réglages, les catégories, les paramètres mécaniques, les profils et les commandes de l'interface. L'anglais reste la langue source du dictionnaire de traduction.

### 4. Profils et réglages spécifiques à chaque véhicule

Le fonctionnement par véhicule a été enrichi pour éviter d'avoir à refaire les réglages à chaque changement de voiture.

Le système distingue trois niveaux :

1. **Profil de boîte** : type de grille, géométrie, rapports, verrouillages et comportement de base.
2. **Réglages propres au véhicule** : sensations et effets pouvant varier d'une voiture à l'autre.
3. **Réglages communs du matériel** : calibration et paramètres qui doivent rester cohérents pour le cockpit.

Fonctionnement :

- SimHub détecte le jeu et le véhicule à partir de ses données de télémétrie.
- Le plugin mémorise les véhicules récemment détectés.
- Un profil peut être associé à un véhicule.
- Si une configuration spécifique existe, ses réglages sont chargés automatiquement ; sinon, le véhicule hérite des réglages du profil actif.
- L'enregistrement des réglages par véhicule est volontaire : il faut utiliser l'action de sauvegarde.
- La réinitialisation d'un véhicule supprime sa personnalisation et restaure l'héritage du profil.
- Les modifications non enregistrées sont conservées temporairement en mémoire lors des changements de véhicule ou de profil, pour éviter de les perdre pendant une session.

Les réglages spécifiques au véhicule ne remplacent pas la géométrie de grille ni la calibration matérielle communes au profil et au cockpit.

### 5. Garage avec photos des véhicules

Un onglet **Garage** permet de parcourir les véhicules reconnus par SimHub. Il comprend :

- une liste des véhicules récemment détectés ;
- une recherche par nom de véhicule ou par jeu ;
- l'indication du véhicule actuellement utilisé ;
- l'indication de la présence ou non d'un réglage personnalisé ;
- une fiche détaillée avec le profil associé et l'état des réglages ;
- la possibilité d'associer une photo locale à chaque véhicule ;
- les commandes pour choisir ou supprimer une photo ;
- les commandes de sauvegarde et de réinitialisation des réglages du véhicule courant.

La sélection d'un autre véhicule dans le Garage sert à consulter sa fiche : elle ne change pas la configuration active du levier. La sauvegarde et la réinitialisation des réglages sont réservées au véhicule actuellement détecté par le jeu.

#### Images : formats, taille et stockage

Formats acceptés : **JPG, JPEG, PNG, BMP et GIF**.

Taille maximale du fichier : **15 Mo**.

Aucune dimension en pixels obligatoire n'est imposée par le plugin. Pour un affichage propre dans les cartes, une photo paysage d'environ **1200 × 675 pixels (16:9)** est conseillée. Les images remplissent leur zone d'affichage : une partie de la photo peut donc être recadrée selon le format de la carte ou de la fiche.

Les photos sont copiées dans le dossier local du plugin, et non simplement référencées à leur emplacement d'origine :

```text
%LOCALAPPDATA%\AB9ActiveShifter\VehicleImages
```

L'association utilise le couple **jeu + identifiant/modèle du véhicule**. Cela évite de confondre deux voitures portant le même nom dans deux simulateurs différents. Le nom de fichier est généré à partir d'une empreinte de cette identité.

Les photos restent disponibles après fermeture de SimHub, même si le fichier original a été déplacé ou supprimé. Elles ne sont pas téléchargées depuis Internet : l'utilisateur choisit ses propres images.

### 6. Nouvelle grille H 4+R pour les voitures anciennes

Ajout d'une véritable grille **H4R** destinée notamment aux voitures de rallye historiques et anciennes, par exemple les Escort Mk1/Mk2 ou Alpine A110.

Il s'agit bien d'une boîte quatre rapports avant + marche arrière, et non d'une grille 6+R dont les cinquième et sixième rapports seraient simplement désactivés.

Disposition par défaut :

- première et deuxième à gauche ;
- troisième et quatrième au centre ;
- marche arrière dans l'emplacement extérieur arrière ;
- emplacement extérieur restant vide.

La disposition peut être adaptée avec les options de miroir des colonnes et des emplacements pour correspondre aux différentes positions de marche arrière selon les véhicules.

Mappage de sortie par défaut :

- rapports 1 à 4 : boutons 1 à 4 ;
- marche arrière : bouton 8.

Un profil prédéfini **4+R classic rally** est inclus.

### 7. Actions SimHub et pilotage via Stream Deck

Plusieurs actions SimHub sont disponibles pour piloter le plugin depuis un Stream Deck, un bouton de volant, un raccourci ou une automatisation.

| Action SimHub | Fonction |
|---|---|
| `EnableShifter` | Active le shifter. |
| `DisableShifter` | Désactive le shifter. |
| `ToggleShifterFFB` | Inverse l'état actif/inactif. |
| `RefreshShifter` | Actualise la connexion native AB9 et relit son mode/firmware. En mode virtuel, les périphériques se reconnectent automatiquement. |
| `NextProfile` | Passe au profil suivant. |
| `PreviousProfile` | Revient au profil précédent. |
| `SelectProfile` | Sélectionne un profil par son nom exact, fourni comme argument de l'action. |
| `ReleaseAllGears` | Action de sécurité : libère les rapports, déclenche l'arrêt d'urgence et désactive le shifter. |
| `ToggleLockout` | Active ou libère le verrouillage configuré. |
| `EngageLockout` | Engage le verrouillage. |
| `ReleaseLockout` | Libère le verrouillage. |

`EnableShifter` et `DisableShifter` sont des actions explicites et répétables : contrairement à un simple toggle, plusieurs appels successifs ne risquent pas de désynchroniser l'état d'un bouton Stream Deck.

Exemple de scénario d'automatisation :

1. désactiver le shifter avec `DisableShifter` ;
2. lancer un simulateur de vol et le logiciel MOZA nécessaire ;
3. fermer le simulateur de vol ;
4. fermer le logiciel MOZA ;
5. appeler `RefreshShifter` ;
6. réactiver le shifter avec `EnableShifter`.

Le plugin SimHub reste chargé pendant cette séquence : il n'est pas nécessaire de le décharger puis de le recharger.

### 8. DLL compagnon : overlay de changement de profil de boîte

Le dépôt contient également une **DLL compagnon dédiée à l'overlay**, dans le dossier `AB9 Overlay`.

Cet overlay affiche le **changement de profil de boîte de vitesses** : il permet de visualiser quel profil de boîte est sélectionné lorsque l'utilisateur passe d'une configuration à une autre (par exemple H-pattern, séquentielle ou une autre grille configurée).

Il ne s'agit donc **pas** d'un indicateur du rapport engagé ni d'un affichage à chaque passage de vitesse. Son rôle est d'informer visuellement l'utilisateur du changement de profil de boîte.

La DLL de l'overlay est fournie dans ce même dépôt, dans `AB9 Overlay`, en complément du plugin principal `AB9 Active Shifter`. Elle doit être compilée et installée selon les instructions et le projet propres à ce dossier.

## Fonctions héritées du projet d'origine

Le fork conserve également les fonctions principales du plugin :

- plusieurs grilles H (7+R, 6+R, 5+R et variantes), séquentiel et PRND ;
- frein à main analogique avec courbes de résistance et retour amorti ;
- largeur de grille, course, ouvertures de créneaux, parois, crans et centrage neutre configurables ;
- verrouillages de rapports et de zones ;
- effets de télémétrie : vibrations moteur, limiteur, ABS, antipatinage, impacts de route, embrayage et refus de rapport ;
- passage de rapport sans embrayage avec synchronisation du régime (*float shifting*), selon les données disponibles ;
- profils prédéfinis, profils personnalisés et import/export ;
- sortie des rapports par vJoy ou SimHub Control Mapper ;
- mode natif AB9 et mode DirectInput FFB générique ;
- outils de calibration, diagnostics et traces.

## Installation

Le plugin principal est fourni sous forme de DLL **.NET Framework 4.8**. Le dépôt contient également le composant compagnon **AB9 Overlay**, qui affiche les changements de profil de boîte (et non les rapports engagés).

Deux méthodes d'installation sont possibles.

### Méthode 1 — Installation manuelle

1. Fermer SimHub.
2. Copier la DLL compilée du plugin principal :
   ```text
   src\AB9ActiveShifter\bin\Release\AB9ActiveShifter.dll
   ```
3. Si vous souhaitez également utiliser l'overlay, copier la DLL compilée du composant depuis le dossier de sortie du projet situé dans `AB9 Overlay`.
4. Coller la ou les DLL dans le dossier d'installation de SimHub, généralement :
   ```text
   C:\Program Files (x86)\SimHub\
   ```
5. Redémarrer SimHub.
6. Activer **AB9 Active Shifter** dans **Settings → Plugins**, puis ouvrir la page de configuration **AB9 Shifter**.

L'installation de **AB9 Overlay** est facultative : le plugin principal fonctionne sans ce composant compagnon.

### Méthode 2 — Installation automatique (recommandée)

Le dépôt fournit un script PowerShell `install.ps1` à la racine du projet. Depuis cette racine :

1. Lancer `install.ps1` dans PowerShell.
2. Le script compile le plugin principal en configuration `Release`.
3. Il propose ensuite de compiler et d'installer également **AB9 Overlay** :
   - répondre `Y` pour inclure l'overlay ;
   - répondre `N` pour installer uniquement le plugin principal.
4. Le script ferme SimHub si nécessaire, copie les DLL sélectionnées dans son dossier d'installation et redémarre SimHub si celui-ci était ouvert (sauf option contraire).

Le script peut demander une élévation des droits administrateur pour copier les fichiers dans le dossier de SimHub. Les options `-SkipBuild`, `-NoRestart` et `-SimHubDir` permettent d'adapter son comportement ; voir l'aide du script avec `Get-Help .\install.ps1`.

### Après l'installation

- Vérifier que **AB9 Active Shifter** est activé dans **Settings → Plugins**.
- Configurer la base, choisir la méthode de sortie des rapports et vérifier chaque rapport à faible puissance avant utilisation.
- Si l'overlay a été installé, vérifier également son activation/configuration dans SimHub selon le composant fourni.

Les dépendances de sortie (par exemple vJoy ou SimHub Control Mapper) doivent être configurées selon le mode choisi. Se reporter aux guides du dépôt pour les étapes détaillées.

## Compilation depuis les sources

Prérequis : Windows, .NET SDK compatible avec le projet, assemblies de référence .NET Framework 4.8 et SimHub pour une compilation contre les véritables assemblies SimHub. Les stubs fournis permettent de compiler sans installation SimHub.

Compilation avec les stubs :

```powershell
dotnet build AB9ActiveShifter.sln -c Release -p:UseSimHubStubs=true
```

Tests :

```powershell
dotnet test tests/AB9ActiveShifter.Tests
```

Pour une compilation liée à une installation SimHub, définir `SimHubDir` selon les instructions du projet et compiler avec `UseSimHubStubs=false`.

## État du développement

La version documentée ici correspond à la base de travail **Stable 0.10**.

Les évolutions déjà intégrées comprennent notamment le Garage illustré, la gestion des réglages par véhicule, la localisation française, la grille H4R et les protections contre les oscillations.

Les prochaines améliorations envisagées portent sur le réalisme mécanique des rapports et l'affinage du comportement séquentiel. Le travail de comparaison avec une boîte séquentielle commerciale comme la Simagic Q1S doit donc être considéré comme un objectif progressif, et non comme une fonctionnalité terminée.

## Sécurité

Une base MOZA AB9 peut développer jusqu'à **12 Nm**. Un réglage incorrect ou un comportement inattendu peut provoquer des blessures ou endommager le matériel.

- Commencer avec un gain faible.
- Garder les mains et les doigts hors des zones de pincement.
- Tester les changements de profil et les actions d'automatisation à faible puissance.
- Vérifier le comportement des butées, du retour au neutre et des verrouillages avant toute utilisation intensive.
- Utiliser l'arrêt d'urgence ou couper les forces en cas de comportement anormal.

Utilisation à vos risques. Lire également la documentation de sécurité du projet d'origine.

## Remerciements et attribution

Ce dépôt est un fork du projet original **[ab9-shifter-simhub-plugin](https://github.com/Gugic/ab9-shifter-simhub-plugin)**. Merci aux auteurs et contributeurs du projet d'origine pour leur travail.

Conserver les fichiers de licence, notices et attributions du dépôt amont. Consulter `LICENSE` et `NOTICE.md` avant redistribution.
