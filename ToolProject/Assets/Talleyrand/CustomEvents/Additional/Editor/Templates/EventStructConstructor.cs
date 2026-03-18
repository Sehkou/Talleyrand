// Author: Clement PERSYN

using GluonGui.WorkspaceWindow.Views.WorkspaceExplorer;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Talleyrand.CustomEvent.Additional
{
    public class EventStructConstructor : ScriptableWizard
    {
        public string scriptType;

        private static readonly string template = File.ReadAllText("Assets/Talleyrand/CustomEvents/Additional/Editor/Templates/StructEventTemplate.cs.txt");

        public const string FOLDER_PATH = "Assets/Talleyrand/CustomEvents/ScriptableObject/CustomEvent";
        public const string MENU_NAME = "Custom";
        public const string SCRIPT_NAME_SUFFIX = "Event";

        public static void CreatePopUp()
        {
            ScriptableWizard.DisplayWizard<EventStructConstructor>("Create CustomEventStruct", "CREATE");
        }

        public static void CreateScript(string pScriptType, string pPath = FOLDER_PATH, string pMenuName = MENU_NAME)
        {
            string lScript = template;
            string lScriptName = CreateScriptName(pScriptType);
            string lFullPath = pPath + "/" + lScriptName + ".cs";

            lScript = lScript.Replace("#SCRIPTNAME#", lScriptName);
            lScript = lScript.Replace("#TYPE", pScriptType);
            lScript = lScript.Replace("#MENU", pMenuName);

            if (File.Exists(lFullPath)) File.Delete(lFullPath);

            File.WriteAllText(lFullPath, lScript);

            AssetDatabase.Refresh();
        }

        private static string CreateScriptName(string pType)
        {
            if (string.IsNullOrEmpty(pType)) return pType;

            string lFirstLetter = pType[0].ToString().ToUpper();
            string lRemainder = pType.Substring(1);

            return lFirstLetter + lRemainder + SCRIPT_NAME_SUFFIX;
        }

        void OnWizardCreate()
        {
            CreateScript(scriptType);
        }

        void OnWizardUpdate()
        {
            if (scriptType == "") helpString = "Please choose a script Type";
            else helpString = "";
        }
    }
}