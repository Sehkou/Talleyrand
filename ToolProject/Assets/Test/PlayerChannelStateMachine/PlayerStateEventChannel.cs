using Talleyrand.Events;
using UnityEngine;

[CreateAssetMenu(fileName = "PlayerStateEventChannel", menuName = "Talleyrand/Events/State Machines/Player/PlayerStateEventChannel")]
public sealed class PlayerStateEventChannel : EventChannel<PlayerState> { }
