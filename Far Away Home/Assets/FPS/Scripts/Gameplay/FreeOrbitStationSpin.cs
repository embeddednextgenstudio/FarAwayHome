using UnityEngine;
namespace FarAwayHome.Gameplay
{
 public sealed class FreeOrbitStationSpin : MonoBehaviour
 {
  void Update(){transform.Rotate(Vector3.up, .35f * Time.deltaTime, Space.Self);}
 }
}
