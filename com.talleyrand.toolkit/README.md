# Talleyrand Toolkit (`com.talleyrand.toolkit`)

Package Unity UPM modulaire inspiré du confort et des workflows d'**Unreal Engine**, conçu pour **Unity 6 (`6000.0+`)** avec une séparation `.asmdef` stricte, zéro allocation GC sur les chemins chauds et aucune modification imposée à l'éditeur des autres membres de l'équipe.

> **Documentation interactive à slides** : une fois le package installé dans Unity, ouvrez **`Talleyrand > Open Documentation`** (ou ouvrez directement [`Documentation~/index.html`](./Documentation~/index.html) dans votre navigateur) pour parcourir les carrousels illustrés module par module.

---

## Sommaire
1. [Installation & Mises à jour (Git UPM)](#installation--mises-à-jour-git-upm)
2. [Project Window, Dossiers colorés & Content Drawer (Opt-In)](#1-project-window-dossiers-colorés--content-drawer-opt-in)
3. [ScriptableObject Event Bus & Event Channels Window](#2-scriptableobject-event-bus--event-channels-window)
4. [Finite / Channel State Machines & Scaffolding C#](#3-finite--channel-state-machines--scaffolding-c)
5. [Inspector Utilities (`[Button]`, `[TagSelector]`, Lifecycle)](#4-inspector-utilities-button-tagselector-lifecycle)
6. [Architecture des Assemblies (`.asmdef`)](#architecture-des-assemblies-asmdef)

---

## Installation & Mises à jour (Git UPM)

Dans votre projet Unity (`6000.0+`) :
1. Ouvrez **`Window > Package Manager`**
2. Cliquez sur **`+` > `Add package from git URL...`**
3. Collez l'URL :
   ```text
   https://github.com/Sehkou/Talleyrand.git?path=/com.talleyrand.toolkit#main
   ```
   *(Utilisez `#dev` pour suivre la branche de développement, ou un tag `#v0.2.0` pour figer une version précise en production.)*
4. **Pour mettre à jour après un `git push`** : Unity verrouille le commit installé dans `Packages/packages-lock.json`. Cliquez simplement sur **`Update`** sur **Talleyrand Toolkit** dans le Package Manager quand vous souhaitez récupérer la nouvelle version.

---

## 1. Project Window, Dossiers colorés & Content Drawer (Opt-In)

Au lieu d'imposer un second explorateur de fichiers, Talleyrand enrichit directement la fenêtre **Project native** d'Unity et lui couple un onglet **Recent Files**.

![Content Drawer Project & Flat Colored Folders](./Documentation~/images/drawer-project-colored.jpg)

- **100 % respectueux de l'équipe par défaut** : à l'importation du package, la fenêtre Project reste **strictement identique à Unity natif** (`EnableContentDrawerMode = false`, `FolderTreeScale = 1.0`). Les préférences sont enregistrées par développeur dans `UserSettings/` (ignoré par Git).
- **Dossiers *flat* colorés & Favoris (toujours disponibles)** : clic droit sur un dossier → `Folder Color...` teinte la vraie silhouette *flat* d'Unity (avec héritage automatique aux sous-dossiers et zéro carré de masquage), et `Toggle Favorite` marque vos assets clés d'une étoile `★`.
- **Mode Content Drawer (`Ctrl + Espace` / `Ctrl + H`)** :
  - **`Ctrl + Espace`** ouvre/ferme le tiroir flottant en bas avec les 2 onglets **`Project` | `Recent Files`** (focalisé sur `Project`, zoom et taille mémorisés).
  - **`Ctrl + H`** ouvre ce même tiroir directement sur l'onglet **`Recent Files`** (historique MRU par GUID + filtre `Favorites`).
  - **Cadenas (`🔒`) & Auto-close** : tant que le cadenas en haut à droite est ouvert, le tiroir se referme automatiquement au clic externe ou dès la fin d'un **Drag & Drop** vers la Scène, la Hierarchy ou l'Inspector.
  - **Scaling de l'arbre gauche** : redimensionne les icônes et le texte des dossiers à gauche (`100 %` à `160 %`) sans affecter la fenêtre Hierarchy.

<details>
<summary><strong>Voir les autres vues (Menu contextuel, Color Picker, Recent Files, Favoris &amp; Préférences)</strong></summary>
<br/>

| Menu clic droit natif | Palette & Color Picker libre |
| :---: | :---: |
| ![Context Menu](./Documentation~/images/drawer-folder-context-menu.jpg) | ![Folder Color Picker](./Documentation~/images/folder-color-picker.png) |

**Historique automatique `Recent Files` (`Ctrl + H`) :**
![Recent Files History](./Documentation~/images/drawer-recent-history.jpg)

**Filtre `Favorites` (`★`) :**
![Recent Files Favorites](./Documentation~/images/drawer-recent-favorites.jpg)

**Préférences par utilisateur (`Edit > Preferences > Talleyrand > Project Window`) :**
![Project Window Preferences](./Documentation~/images/preferences-project-window.png)

</details>

---

## 2. ScriptableObject Event Bus & Event Channels Window

Bus d'événements découplé basé sur des `ScriptableObject` typés (`VoidEventChannel`, `Int`, `Float`, `Bool`, `String`, `Vector2`, `Vector3`, `GameObject`, `Transform`, ou n'importe quel `struct` / `enum` personnalisé).

| Déclaration dans un composant | Abonnement & Émission |
| :---: | :---: |
| ![EventChannel Fields](./Documentation~/images/code-event-channel-fields.png) | ![EventChannel API](./Documentation~/images/code-event-channel-api.png) |

- **Zéro allocation GC & ré-entrant** : itération en boucle inverse supportant `Unregister` en plein `Raise()` sans copie défensive ; supporte `Register`/`Unregister` classiques ou le token struct `Subscribe` (`IDisposable`).
- **Fenêtre de supervision `Talleyrand > Event Channels`** :
  - **Channels** : filtres rapides, scanner des objets de la scène connectés au channel sélectionné, `Log On Raise` et émission manuelle de payloads de test.
  - **Activity (`#if DEBUG`)** : journal en temps réel des émissions en Play Mode (horodatage, frame exacte, channel, payload, nombre d'abonnés).
  - **New Channel** : générateur de scripts `*EventChannel.cs` avec aperçu en direct vers le dossier centralisé du projet (`Assets/Channels/` par défaut, déplaçable avec migration automatique des GUID dans `Project Settings > Talleyrand > Events`).

![Event Channels Window](./Documentation~/images/event-window-channels.png)

<details>
<summary><strong>Voir les onglets Live Activity et New Channel Generator</strong></summary>
<br/>

**Télémétrie temps réel en Play Mode (`Activity`) :**
![Event Activity](./Documentation~/images/event-window-activity.png)

**Générateur visuel de nouveaux canaux (`New Channel`) :**
![New Channel Generator](./Documentation~/images/event-window-new-channel.png)

</details>

---

## 3. Finite / Channel State Machines & Scaffolding C#

Deux modèles complémentaires de machines à états finies pilotées par un `enum` fermé, protégées contre la ré-entrance (file FIFO) et les boucles infinies de transitions (circuit breaker à 8 transitions consécutives).

- **`Create > Scripting > C# Struct / C# Enum`** : création directe de `struct` (pré-annoté `[System.Serializable]`) et d'`enum` dans le menu Scripting natif d'Unity.
- **Scaffolding complet en 1 clic droit** (`Create > Talleyrand > State Machine` ou `Channel State Machine` depuis un `enum` ou un dossier vide) :
  - Génère la classe de machine, une classe `FiniteState<TEnum>` (`Enter`, `Execute`, `FixedExecute`, `Exit`) par état, le routeur `EventToState`, le channel typé et instancie automatiquement les 3 assets `.asset` (`ChangeState`, `StateEntered`, `StateExited`) dans `SO/`.

| Création directe `C# Struct` / `C# Enum` | Menus de scaffolding `Create > Talleyrand` |
| :---: | :---: |
| ![Create Scripting](./Documentation~/images/context-create-scripting.png) | ![Create Talleyrand](./Documentation~/images/context-create-talleyrand.jpg) |

**Inspector `ChannelStateMachine` (diagnostics temps réel & transitions forcées) + table `EventToState` :**
![State Machine Inspector](./Documentation~/images/inspector-state-machine.jpg)

---

## 4. Inspector Utilities (`[Button]`, `[TagSelector]`, Lifecycle)

Outils d'ergonomie Inspector légers sans dépendance externe :

- **`[Button]`** : affiche un bouton cliquable dans l'Inspector (en Edit Mode et/ou Play Mode) au-dessus de n'importe quelle méthode de `MonoBehaviour` ou `ScriptableObject`.
- **`[TagSelector]`** : transforme un champ `string` en menu déroulant listant les tags Unity du projet + `<Any (No Filter)>`.
- **`ComponentEventHandler` & `UIComponentEventHandler`** : relais modulaires pour les événements de cycle de vie Unity, collisions/triggers 3D & 2D (avec filtrage par tag) et pointeurs UI.

| Code `[Button]` | Rendu Inspector `[Button]` |
| :---: | :---: |
| ![Button Code](./Documentation~/images/code-button-attribute.png) | ![Button Inspector](./Documentation~/images/inspector-button-attribute.jpg) |

| Code `[TagSelector]` | Rendu Inspector `[TagSelector]` |
| :---: | :---: |
| ![TagSelector Code](./Documentation~/images/code-tag-selector.png) | ![TagSelector Inspector](./Documentation~/images/inspector-tag-selector.jpg) |

---

## Architecture des Assemblies (`.asmdef`)

| Assembly | Cible | Contenu |
| :--- | :--- | :--- |
| `Talleyrand.Utils` | Runtime | `[Button]`, `[TagSelector]`, `ComponentEventHandler`, `UIComponentEventHandler` |
| `Talleyrand.Utils.Editor` | Editor | Drawers Inspector, `C# Struct` / `C# Enum`, lanceur de doc & export `.tgz` |
| `Talleyrand.Events` | Runtime | `EventChannel<T>`, canaux natifs, listeners, `FiniteStateMachine<T>`, `ChannelStateMachine<T>`, `EventToState` |
| `Talleyrand.Events.Editor` | Editor | Fenêtre `Event Channels`, scanner de scène, générateurs C#, `ProjectSettings` |
| `Talleyrand.ProjectWindow.Editor` | Editor | Dossiers *flat* colorés, favoris, `Recent Files` (`Ctrl+H`) et Content Drawer (`Ctrl+Espace`) |
