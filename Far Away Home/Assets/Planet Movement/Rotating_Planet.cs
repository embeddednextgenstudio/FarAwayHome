using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Rotating_Planet : MonoBehaviour
{
    public float rotationSpeed = 50f;

    private void Update()
    {
        transform.Rotate(0, rotationSpeed * Time.deltaTime, 0);
    }
}