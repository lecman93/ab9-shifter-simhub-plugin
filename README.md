# AB9 Active Shifter — SimHub

Plugin communautaire permettant d'utiliser le **MOZA AB9** comme shifter actif dans SimHub. Il propose des sensations de boîte séquentielle et de boîte en H, avec des profils et des réglages adaptés aux différentes grilles.

**Version : 0.31.4**

## Fonctionnalités

- Modes de boîte séquentielle et H-pattern.
- Profils de réglages sélectionnables et mémorisables.
- Association automatique d'un profil à un véhicule détecté par SimHub.
- Gestion des véhicules connus depuis l'onglet **Garage**.
- Réglages spécifiques par véhicule.
- Interface française et anglaise.
- Commandes Stream Deck pour les fonctions de gestion des profils et du shifter.
- Overlay compagnon optionnel, lorsqu'il est inclus dans la distribution.

## Grilles H-pattern

### 4+R Sport — Nouveau en 0.31.4

Ajout d'un preset **4+R Sport**, basé sur les réglages de la 5+R Sport.

- Géométrie H4R : 1/2 à gauche, 3/4 au centre, marche arrière à droite.
- Largeur de grille et guidage issus de la base Sport.
- Réglages de ressenti adaptés à la géométrie 4+R.
- Le preset 4+R classique reste disponible.

### 5+R Sport

- Grille compacte.
- Couloirs resserrés.
- Guidage adapté à la conduite sportive.
- Résistance différenciée à l'engagement et au désengagement des rapports.

### 6+R

- Cartographie dédiée à six rapports et marche arrière.
- Géométrie adaptée à la disposition des rapports.
- Gestion spécifique du verrouillage de marche arrière.

## Comportement H-pattern

Le comportement H-pattern distingue plusieurs éléments :

- Guidage dans les couloirs.
- Résistance progressive aux parois.
- Amortissement et absorption des rebonds.
- Centrage transversal au neutre, selon le preset.
- Résistance différenciée à l'entrée et à la sortie d'un rapport sur les grilles Sport.
- Verrouillage de marche arrière selon la vitesse et le sens de déplacement, lorsque le preset le prévoit.

Le verrouillage de marche arrière est destiné à éviter une sélection accidentelle en roulant en marche avant.

Seuils configurés :
- Activation au-dessus de 20 km/h.
- Libération sous 15 km/h.
- Libération également en marche arrière.

Une télémétrie indisponible ou périmée ne doit pas maintenir le verrouillage actif.

## Boîte séquentielle

La version stable conserve le mode séquentiel standard.

**Sequential V2 a été retiré** et ne fait plus partie des presets de cette version.

L'impulsion de passage de rapport a été ajustée pour rendre le claquement plus perceptible en conduite, sans modifier volontairement la course ni le ressort de base.

Les réglages séquentiels restent indépendants des modifications H-pattern.

## Garage — Association des profils aux véhicules

L'onglet **Garage** permet d'associer un véhicule déjà détecté par SimHub à un profil.

1. Ouvrir l'onglet Garage.
2. Sélectionner un véhicule.
3. Choisir le profil souhaité.
4. Cliquer sur **Associer le profil**.

Deux situations sont possibles :

- **Véhicule actuellement chargé :** le profil est associé et appliqué immédiatement, si le plugin est disponible.
- **Véhicule déjà détecté, mais non chargé :** l'association est enregistrée et le profil sera appliqué à la prochaine détection du véhicule.

Un véhicule ne doit être associé qu'à un seul profil. Lorsqu'il est affecté à un nouveau profil, il est retiré de son ancienne association.

Les réglages personnalisés propres au véhicule restent gérés séparément.

### Correction du Garage — 0.31.4

Correction d'un problème qui empêchait l'association d'un profil depuis le Garage.

La liste des profils était reconstruite lors de chaque rafraîchissement périodique de l'interface, ce qui pouvait effacer la sélection avant l'enregistrement.

Corrections :
- La liste des profils n'est reconstruite que lorsque les profils disponibles changent.
- La sélection de l'utilisateur est conservée pendant les rafraîchissements.
- Le bouton d'association peut être activé après le choix d'un profil.
- Le Garage est actualisé après l'association.

**Limitation :** un véhicule doit avoir été détecté au moins une fois par SimHub pour apparaître dans le Garage.

## Historique des corrections

### Version 0.31.4

- Ajout du preset **4+R Sport**, basé sur les réglages de la 5+R Sport avec une cartographie H4R.
- Conservation du preset 4+R classique.
- Correction de la sélection du profil dans le Garage.
- Conservation de la sélection pendant les rafraîchissements périodiques.
- Actualisation du Garage après association d'un profil.

### Version 0.31.3

- Ajout de l'association manuelle d'un profil à un véhicule depuis le Garage.
- Application immédiate du profil lorsque le véhicule sélectionné est celui actuellement chargé et que le plugin est disponible.
- Enregistrement de l'association pour la prochaine détection lorsque le véhicule n'est pas chargé.
- Déplacement du véhicule depuis son ancien profil vers le nouveau.

### Version 0.31.2

- Ajustement du claquement séquentiel pour le rendre plus perceptible en jeu.
- Amélioration des presets 5+R Sport et 6+R.
- Ajout d'une réponse directionnelle différenciée sur les grilles Sport : engagement plus ferme et désengagement facilité.
- Ajustement de la logique de verrouillage de marche arrière.
- Correction du placement du verrouillage pour ne pas gêner les rapports supérieurs prévus par la cartographie.
- Retrait de Sequential V2 des presets et des noms réservés.

## Installation

### Installation manuelle

1. Fermer SimHub.
2. Sauvegarder la DLL actuellement installée.
3. Copier `AB9ActiveShifter.dll` dans le dossier d'installation de SimHub, généralement :

   `C:\Program Files (x86)\SimHub\`

4. Redémarrer SimHub.
5. Activer **AB9 Active Shifter** dans SimHub si nécessaire.

Si une DLL d'overlay compagnon est fournie, son installation reste facultative.

### Installation avec PowerShell

Si le dépôt contient `install.ps1` :

1. Fermer SimHub.
2. Ouvrir PowerShell dans le dossier du dépôt.
3. Exécuter :

   `.\install.ps1`

4. Suivre les instructions du script. L'installation de l'overlay compagnon peut être proposée si celui-ci est présent.

## Compilation depuis les sources

Prérequis :
- Windows.
- SDK .NET compatible avec la solution.
- SimHub installé pour les tests d'intégration.

Depuis la racine du dépôt :

```powershell
dotnet build AB9ActiveShifter.sln -c Release -p:UseSimHubStubs=true
dotnet test tests/AB9ActiveShifter.Tests
```

La compilation avec `UseSimHubStubs=true` ne remplace pas les essais réels dans SimHub avec le matériel AB9.

## Notes et dépannage

- Fermer SimHub avant de remplacer la DLL.
- Conserver une copie de la DLL précédente pour pouvoir revenir à la version précédente.
- Si un véhicule n'apparaît pas dans le Garage, vérifier qu'il a bien été détecté par SimHub.
- Si un changement de profil est refusé pour le véhicule actuellement chargé, vérifier que le plugin n'est pas occupé et que la base AB9 est disponible.
- Tester les nouveaux presets à faible intensité avant d'augmenter les forces.
- Le plugin officiel SimHub Motion n'est pas modifié par ce projet.

## Avertissement

Projet communautaire non officiel. Il n'est ni développé, ni approuvé, ni garanti par MOZA Racing ou SimHub. Utilisation à vos risques.