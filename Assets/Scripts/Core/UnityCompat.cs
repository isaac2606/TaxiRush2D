using UnityEngine;

namespace TaxiRush2D
{
    /// <summary>
    /// Cross-version compatibility helpers supporting both Unity 2022.3 LTS and Unity 6.
    /// </summary>
    public static class UnityCompat
    {
        public static Vector2 GetVelocity(Rigidbody2D rb)
        {
#if UNITY_6000_0_OR_NEWER
            return rb.linearVelocity;
#else
            return rb.velocity;
#endif
        }

        public static void SetVelocity(Rigidbody2D rb, Vector2 velocity)
        {
#if UNITY_6000_0_OR_NEWER
            rb.linearVelocity = velocity;
#else
            rb.velocity = velocity;
#endif
        }

        public static void SetLinearDrag(Rigidbody2D rb, float drag)
        {
#if UNITY_6000_0_OR_NEWER
            rb.linearDamping = drag;
#else
            rb.drag = drag;
#endif
        }

        public static void SetAngularDrag(Rigidbody2D rb, float drag)
        {
#if UNITY_6000_0_OR_NEWER
            rb.angularDamping = drag;
#else
            rb.angularDrag = drag;
#endif
        }

        public static T FindFirst<T>() where T : Object
        {
#if UNITY_6000_0_OR_NEWER
            return Object.FindAnyObjectByType<T>();
#else
            return Object.FindObjectOfType<T>();
#endif
        }

        public static T[] FindAll<T>() where T : Object
        {
#if UNITY_6000_0_OR_NEWER
            return Object.FindObjectsByType<T>();
#else
            return Object.FindObjectsOfType<T>();
#endif
        }
    }
}
