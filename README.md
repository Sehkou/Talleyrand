# Talleyrand — Unity UPM Comfort & Architecture Toolkit

Dépôt officiel du package Unity UPM **`com.talleyrand.toolkit`** (`Unity 6000.0+`) et de son projet bac-à-sable de développement `ToolProject`.

- **Package UPM** : [`com.talleyrand.toolkit/`](./com.talleyrand.toolkit)
- **Documentation interactive à slides (HTML)** : [`com.talleyrand.toolkit/Documentation~/index.html`](./com.talleyrand.toolkit/Documentation~/index.html) *(accessible directement dans Unity via le menu **`Talleyrand > Open Documentation`**)*

---

## Installation rapide (Package Manager Git URL)

Dans n'importe quel projet **Unity 6 (`6000.0+`)** → **`Window > Package Manager > + > Add package from git URL...`** :

```text
https://github.com/Sehkou/Talleyrand.git?path=/com.talleyrand.toolkit#main
```

> **Mises à jour maîtrisées** : Unity fige le commit installé dans `Packages/packages-lock.json`. Vos autres projets ne changent jamais dans votre dos ; cliquez simplement sur **`Update`** dans le Package Manager après un `git push` quand vous voulez récupérer une nouveauté.

---

## Aperçu visuel des modules

### 1. Project Window, Dossiers *flat* colorés & Content Drawer (Opt-In)
À l'importation, la fenêtre Project reste **100 % native** pour ne jamais surprendre un autre développeur. Chacun dispose des couleurs de dossiers *flat* au clic droit (`Folder Color...`), des favoris (`★`) et de l'historique **`Recent Files` (`Ctrl + H`)**, et peut activer localement (dans `UserSettings/`) le **mode Content Drawer (`Ctrl + Espace`)** : tiroir flottant à 2 onglets `Project | Recent Files`, cadenas synchronisé, fermeture automatique après un Drag & Drop et scaling de l'arbre des dossiers à gauche.

![Content Drawer & Flat Colored Folders](./com.talleyrand.toolkit/Documentation~/images/drawer-project-colored.jpg)

| Historique `Recent Files` (`Ctrl + H`) | Palette `Folder Color` |
| :---: | :---: |
| ![Recent Files](./com.talleyrand.toolkit/Documentation~/images/drawer-recent-history.jpg) | ![Folder Color Picker](./com.talleyrand.toolkit/Documentation~/images/folder-color-picker.png) |

---

### 2. ScriptableObject Event Bus & Fenêtre `Event Channels`
Canaux d'événements `ScriptableObject` typés zéro allocation GC, ré-entrants, accompagnés d'une fenêtre de supervision (`Talleyrand > Event Channels`) permettant d'inspecter les objets connectés dans la scène, de suivre toutes les émissions en direct en Play Mode (`Activity`) et de générer de nouveaux canaux (`New Channel` ou clic droit sur un `struct`).

![Event Channels Window](./com.talleyrand.toolkit/Documentation~/images/event-window-channels.png)

![Event Channels Live Activity](./com.talleyrand.toolkit/Documentation~/images/event-window-activity.png)

---

### 3. Finite / Channel State Machines & Scaffolding C#
Création directe de **`C# Struct`** et **`C# Enum`** dans `Assets > Create > Scripting`, génération complète d'une `FiniteStateMachine<TEnum>` ou `ChannelStateMachine<TEnum>` (états + channels + assets `.asset`) au clic droit sur un `enum`, diagnostics Play Mode dans l'Inspector et routage déclaratif via `EventToState`.

![State Machine & EventToState Inspector](./com.talleyrand.toolkit/Documentation~/images/inspector-state-machine.jpg)

---

### 4. Inspector Utilities (`[Button]`, `[TagSelector]`, Lifecycle)
Attributs légers `[Button]` (appel de méthodes en Edit/Play Mode sans `CustomEditor`) et `[TagSelector]` (sélection sécurisée de tags avec option `<Any (No Filter)>`), plus `ComponentEventHandler` / `UIComponentEventHandler`.

| `[Button]` dans l'Inspector | `[TagSelector]` dans l'Inspector |
| :---: | :---: |
| ![Inspector Button](./com.talleyrand.toolkit/Documentation~/images/inspector-button-attribute.jpg) | ![Inspector TagSelector](./com.talleyrand.toolkit/Documentation~/images/inspector-tag-selector.jpg) |

---

## Structure du dépôt

```text
Talleyrand/
├── com.talleyrand.toolkit/          # Package UPM distribuable
│   ├── package.json
│   ├── README.md
│   ├── Documentation~/              # Ignoré par l'AssetDatabase Unity (0 Mo en build)
│   │   ├── index.html               # Doc interactive avec 4 carrousels de slides
│   │   └── images/                  # Captures illustrées
│   ├── Utils/                       # Runtime + Editor (.asmdef séparés)
│   ├── Events/                      # Runtime + Editor + Tests EditMode
│   └── ProjectWindow/               # Editor + Tests EditMode
└── ToolProject/                     # Projet Unity 6.7 de développement & tests (lié via file:../../com.talleyrand.toolkit)
```
