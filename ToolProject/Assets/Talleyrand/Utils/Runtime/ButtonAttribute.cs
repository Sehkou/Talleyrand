// Author: Clement PERSYN

using System;

namespace Talleyrand.Utils
{
    /// <summary>
    /// Définit dans quel état de l'éditeur un bouton <see cref="ButtonAttribute"/> est cliquable.
    /// </summary>
    public enum ButtonExecutionMode
    {
        /// <summary>Actif en Edit Mode comme en Play Mode.</summary>
        Always = 0,

        /// <summary>Actif uniquement pendant le Play Mode (recommandé pour le debug runtime).</summary>
        PlayModeOnly = 1,

        /// <summary>Actif uniquement hors Play Mode (utile pour les scripts de setup/baking).</summary>
        EditModeOnly = 2
    }

    /// <summary>
    /// Affiche un bouton dans l'Inspector Unity au-dessus d'une méthode sans paramètre (instance ou statique)
    /// sur tout <c>MonoBehaviour</c> ou <c>ScriptableObject</c>.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method, Inherited = true, AllowMultiple = false)]
    public sealed class ButtonAttribute : Attribute
    {
        /// <summary>Libellé personnalisé du bouton (si <c>null</c>, utilise le nom formaté de la méthode).</summary>
        public string Label { get; }

        /// <summary>Condition d'activation du bouton dans l'éditeur.</summary>
        public ButtonExecutionMode Mode { get; }

        public ButtonAttribute(string label = null, ButtonExecutionMode mode = ButtonExecutionMode.PlayModeOnly)
        {
            Label = label;
            Mode = mode;
        }

        public ButtonAttribute(ButtonExecutionMode mode)
        {
            Label = null;
            Mode = mode;
        }
    }
}
