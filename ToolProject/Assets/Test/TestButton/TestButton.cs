using Talleyrand.Utils;
using UnityEngine;

public class TestButton : MonoBehaviour
{
    [TagSelector] public string tag;

    [Button]
    public void OnClick()
    {
        Debug.Log("Button clicked!");
    }
}
