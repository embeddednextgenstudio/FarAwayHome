using UnityEngine;
using System.Collections;

public class lb_CrowProximity : MonoBehaviour {
	
	void OnTriggerEnter (Collider col) {
		var bird = col.GetComponentInParent<lb_Bird>();
		if (bird) bird.SendMessage("CrowIsClose");
	}

}
