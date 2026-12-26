# Talleyrand Toolkit (`com.talleyrand.toolkit`)

Package UPM modulaire inspiré d'Unreal Engine pour Unity 6 (`6000.0+`), découpé en assemblies strictes sans impact caché sur l'éditeur des autres développeurs.

---

## Installer dans n'importe quel projet Unity

### Méthode 1 — Via URL Git (recommandée)
Dans le projet Unity cible :
1. Ouvrir **`Window > Package Manager`**
2. Cliquer sur **`+` > `Add package from git URL...`**
3. Coller l'URL :
   ```text
   https://github.com/Sehkou/Talleyrand.git?path=/com.talleyrand.toolkit#main
   ```
   *(Remplacer `#main` par `#dev` pour suivre la branche de dev, ou par un tag `#v0.2.0` pour figer une version précise.)*
4. Pour récupérer une nouvelle version après un `git push` : sélectionner **Talleyrand Toolkit** dans le Package Manager et cliquer sur **`Update`**.

### Méthode 2 — Lien local sur disque (`file:`)
Utilisée par `ToolProject` dans ce dépôt (`Packages/manifest.json`) pour éditer et tester le package en direct sans commit intermédiaire :
```json
"com.talleyrand.toolkit": "file:../../com.talleyrand.toolkit"
```

---

## Modules inclus

1. **`Talleyrand.Utils`** (`Utils/`)
   - `[Button]` (appel de méthodes depuis l'Inspector en Edit/Play Mode), `[TagSelector]`, `ComponentEventHandler` & `UIComponentEventHandler`.
   - Menu `Assets > Create > Scripting > C# Struct` et `C# Enum`.
2. **`Talleyrand.Events`** (`Events/`)
   - Event Bus `ScriptableObject` typé sans allocation (`EventChannel<T>`, `VoidEventChannel`, tokens `IDisposable`, télémétrie `#if DEBUG`).
   - `FiniteStateMachine<TState>` & `ChannelStateMachine<TState>` + `EventToState`.
   - Fenêtre **Event Channels** (`Talleyrand > Event Channels`) et génération automatique de channels / state machines au clic droit sur un `struct` ou `enum`.
3. **`Talleyrand.ProjectWindow`** (`ProjectWindow/` — 100 % Editor)
   - **Par défaut à l'importation** : la fenêtre Project reste **100 % native** (aucun redimensionnement, aucune fermeture automatique).
   - **Toujours disponibles** :
     - Clic droit sur un dossier → `Folder Color...` (teinte l'icône *flat* native d'Unity, avec héritage optionnel aux sous-dossiers).
     - Clic droit sur un asset → `Toggle Favorite`.
     - `Ctrl + H` (`Talleyrand > Recent Files`) : fenêtre d'historique des derniers fichiers utilisés.
   - **Mode Content Drawer (Opt-In par utilisateur)** :
     - Activable via `Talleyrand > Enable Content Drawer Mode` ou `Edit > Preferences > Talleyrand > Project Window` (enregistré dans `UserSettings/`, ignoré par Git).
     - Active le tiroir flottant à 2 onglets (`Project` | `Recent Files`) sur `Ctrl + Espace` / `Ctrl + H`, le cadenas synchronisé, la fermeture automatique au clic externe / après un Drag & Drop, et le scaling (icône + texte) de l'arbre des dossiers à gauche.
