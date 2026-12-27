using Talleyrand.Events;
using UnityEngine;

public class Test2 : MonoBehaviour
{
    VoidEventChannel voidEventChannel;


    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()    
    {
        voidEventChannel.Register(Update);
        voidEventChannel.Raise();
    }

    // Update is called once per frame
    void Update()
    {
        
    }
}
