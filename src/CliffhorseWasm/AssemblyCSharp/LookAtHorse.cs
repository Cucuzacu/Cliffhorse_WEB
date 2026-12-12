using UnityEngine;

public class LookAtHorse : MonoBehaviour
{
	private Transform horseTransform;

	private void Start()
	{
		horseTransform = GameObject.Find("Horse").transform;
	}

	private void Update()
	{
		base.camera.transform.LookAt(horseTransform.TransformPoint(new Vector3(0f, 3f, 1f)));
	}
}
