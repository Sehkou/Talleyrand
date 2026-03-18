// Author: Clement PERSYN

using System.IO;
using Unity.VisualScripting;
using UnityEditor;
using UnityEngine;

namespace Talleyrand.CustomEvent.Additional
{
    public class WizardStructSO : ScriptableWizard
    {
        public string scriptName;
        public string scriptType;
        public string path;

        string template = File.ReadAllText("Assets/Talleyrand/CustomEvents/Additional/Editor/Templates/StructEventTemplate.cs.txt");
        const string EventsFolderPath = "Assets/Talleyrand/CustomEvents/ScriptableObject/CustomEvent");

        public static void CreatePopUp()
        {
            ScriptableWizard.DisplayWizard<WizardStructSO>("Create CustomEventStruct", "CREATE");
        }

        void OnWizardCreate()
        {
            //string lFilePath = Path.Combine(Evnt, pClassName + ".cs");
            //string lScript = 
            //Action On Create
        }

        void OnWizardUpdate()
        {
            if (scriptName == "") helpString = "Please choose a name";
            else if (scriptType == "") helpString = "Please choose a script Type";
            else helpString = "";
        }
    }
}