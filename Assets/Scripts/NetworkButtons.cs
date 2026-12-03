using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

public class NetworkButtons : MonoBehaviour
{
    [SerializeField] private string address = "127.0.0.1";
    [SerializeField] private ushort port = 7777;

    public void StartHost()
    {
        var manager = NetworkManager.Singleton;
        if (manager == null || manager.IsListening)
        {
            Debug.LogWarning("This instance is already running or has no NetworkManager. Run the client in a separate game instance.");
            return;
        }

        manager.GetComponent<UnityTransport>()
            .SetConnectionData(address, port, "0.0.0.0");
        manager.StartHost();
    }

    public void StartClient()
    {
        var manager = NetworkManager.Singleton;
        if (manager == null || manager.IsListening)
        {
            Debug.LogWarning("This instance is already running or has no NetworkManager. Run the client in a separate game instance.");
            return;
        }

        manager.GetComponent<UnityTransport>()
            .SetConnectionData(address, port);
        manager.StartClient();
    }
}