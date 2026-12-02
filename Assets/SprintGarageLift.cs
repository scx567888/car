using UnityEngine;

public sealed class SprintGarageLift : MonoBehaviour
{
    [SerializeField] private Transform platform;
    [SerializeField] private Transform[] arms;

    public void SetHeight(float height)
    {
        gameObject.SetActive(height > .025f);
        platform.localPosition = Vector3.up * height;
        for (int i=0;i<arms.Length;i++)
        {
            var arm = arms[i];
            float direction = (i&1)==0 ? 1f : -1f;
            float span = Mathf.Sqrt(Mathf.Max(.30f,4.85f-height*height));
            float x = i<2 ? -.64f : .64f;
            arm.localPosition = new Vector3(x,.06f+height*.5f,0f);
            arm.localRotation = Quaternion.Euler(-direction*Mathf.Atan2(height,span)*Mathf.Rad2Deg,0,0);
            arm.localScale = new Vector3(.11f,.10f,2.2f);
        }
    }
}
