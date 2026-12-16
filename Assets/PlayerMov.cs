using System;
using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;

[Serializable]
public class WheelProperties{

    [HideInInspector] public TrailRenderer skidTrail;

    [HideInInspector] public GameObject skidTrailGameObject;

    public Vector3 localPosition;
    public float turnAngle = 30f;
    public float suspensionLength = 0.5f;

    [HideInInspector] public float lastSuspensionLength = 0.0f;

    public float mass = 16f;
    public float size = 0.5f;
    public float engineTorque = 40f;
    public float brakeStr = 0.5f;
    public bool slidding = false;

    [HideInInspector] public Vector3 slipDirect;
    [HideInInspector] public Vector3 suspensionForceDirect;
    [HideInInspector] public Vector3 wheelPosition;
    [HideInInspector] public bool hasSuspensionSam;
    [HideInInspector] public float wheelCircumference;
    [HideInInspector] public float torque = 0.0f;
    [HideInInspector] public GameObject wheel;
    [HideInInspector] public Vector3 localVelocity;
    [HideInInspector] public float normalForce;
    [HideInInspector] public float angularVelocity;
    [HideInInspector] public float slip;
    [HideInInspector] public Vector2 input = Vector2.zero;
    [HideInInspector] public float braking = 0;

}
public class PlayerMov : MonoBehaviour
{
    public GameObject skidMarkPrefab;
    public float smoothTurn = 0.03f;
    float coefStaticFriction = 2.95f;
    float coefKineticFriction = 0.85f;
    public GameObject wheelPrefab;
    public WheelProperties[] wheel;
    public float wheelGripX = 8f;
    public float wheelGripZ = 42f;
    public float suspensionForce = 90f;
    public float dampAmount = 2.5f;
    public float suspensionForceClamp = 200f;
    private Rigidbody rb;
    [HideInInspector] public bool forwards = true;

    // Assists
    public bool steeringAssist = true;
    public bool throttleAssist = true;
    public bool brakeAssist = true;
    [HideInInspector] public Vector2 userInput = Vector2.zero;
    public float downforce = 0.16f;
    public float driveForce = 100f;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        rb = GetComponent<Rigidbody>();
        if (!rb) rb = gameObject.AddComponent<Rigidbody>();

        foreach (var w in wheel)
        {
            w.wheel = Instantiate(wheelPrefab, transform);
            w.wheel.transform.localPosition = w.localPosition;
            w.wheel.transform.eulerAngles = transform.eulerAngles;
            w.wheel.transform.localScale = 2f * new Vector3(w.size, w.size, w.size);
            w.wheelCircumference = 2f * Mathf.PI * w.size;

            if(skidMarkPrefab != null){
                w.skidTrailGameObject = Instantiate(skidMarkPrefab, w.wheel.transform);
                w.skidTrailGameObject.transform.localPosition = Vector3.zero;
                w.skidTrailGameObject.transform.localRotation = Quaternion.identity;
                w.skidTrailGameObject.transform.parent = null;

                w.skidTrail = w.skidTrailGameObject.GetComponent<TrailRenderer>();
                if(w.skidTrail != null)
                    w.skidTrail.emitting = false;

            }
        }
        rb.centerOfMass += new Vector3(0, -0.5f, 0);
        rb.inertiaTensor *= 1.4f;
    }

    // Update is called once per frame
    void Update()
    {
        // Player input
        Keyboard kb = Keyboard.current;
        float horizontalInput = 0f;
        float verticalInput = 0f;
        bool brakeInput = false;
        if(kb != null)
        {
            horizontalInput = (kb.dKey.isPressed || kb.rightArrowKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed || kb.leftArrowKey.isPressed ? 1f : 0f);
            verticalInput = (kb.wKey.isPressed || kb.upArrowKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed || kb.downArrowKey.isPressed ? 1f : 0f);
            brakeInput = kb.spaceKey.isPressed;
        }
        userInput.x = Mathf.Lerp(userInput.x, horizontalInput / (1 + rb.linearVelocity.magnitude / 28f), 0.2f);
        userInput.y = Mathf.Lerp(userInput.y, verticalInput, 0.2f);
        bool isBraking = brakeInput && forwards;
        if (isBraking) userInput.y = 0;

        float maxSlip = 0;
        // calculate slip
        for (int i = 0; i < wheel.Length; i++){
            maxSlip = Mathf.Max(maxSlip, wheel[i].slip);
        }
        for (int i = 0; i < wheel.Length; i++){
            if(throttleAssist && maxSlip > 0.96f){
                //Reduce throttle if too high
                userInput.y = Mathf.Lerp(userInput.y, 0, maxSlip);
            }

            if ( steeringAssist && maxSlip > 0.7f){
                //Reduce sterring if input is too high
                userInput.x = Mathf.Lerp(userInput.x, 0, 0.05f);
            }
            // Apply counter-steering
            if(maxSlip > 1.0f && wheel[i].localVelocity.magnitude > 0.1f){
                // Calculate the angle the wheel's forward direction and sliding direction
                float angle = Mathf.Atan2(wheel[i].localVelocity.x, wheel[i].localVelocity.z) * Mathf.Rad2Deg;

                // Apple Counter-Steering to match sliding
                wheel[i].input = new Vector2(
                    Mathf.Lerp(wheel[i].input.x, Mathf.Clamp(angle / wheel[i].turnAngle, -1f, 1f), 0.1f), 
                    wheel[i].input.y
                );
            }

            if(brakeAssist && maxSlip > 0.99f){

                //Reduce braking input if slip is too high
                isBraking = false;
            }

            wheel[i].braking = Mathf.Lerp(wheel[i].braking, (float)(isBraking ? 1 :0), 0.2f);
            wheel[i].input = new Vector2(userInput.x, userInput.y);

        }

        
    }
    void FixedUpdate(){

            rb.AddForce(-transform.up * rb.linearVelocity.magnitude * downforce);
            
            foreach(var w in wheel)
            {
                RaycastHit hit;
                float raylen = w.size * 2f + w.suspensionLength;
                Transform wheelObj = w.wheel.transform;
                Transform wheelVisual = wheelObj.GetChild(0);

                wheelObj.localRotation = Quaternion.Euler(0, w.turnAngle * w.input.x, 0);
                w.wheelPosition = transform.TransformPoint(w.localPosition);
                Vector3 velocityAtWheel = rb.GetPointVelocity(w.wheelPosition);
                w.localVelocity = wheelObj.InverseTransformDirection(velocityAtWheel);
                forwards = w.localVelocity.z > 0.1f;
                w.torque = w.engineTorque * w.input.y;

                float inertia = w.mass * w.size * w.size / 2f;
                float lateralVel = w.localVelocity.x;

                bool grounded = Physics.Raycast(w.wheelPosition, -transform.up, out hit, raylen);
                
                Vector3 springDir = Vector3.zero;
            if (grounded)
            {
                float compression = raylen - hit.distance;
                float damping = w.hasSuspensionSam 
                  ? (w.lastSuspensionLength - hit.distance) * dampAmount
                  : 0f;
                w.normalForce = Mathf.Clamp((compression + damping) * suspensionForce, 0f, suspensionForceClamp);
                springDir = hit.normal * w.normalForce;
                w.suspensionForceDirect = springDir;
                w.lastSuspensionLength = hit.distance;
                w.hasSuspensionSam = true;
            }
            else
            {
                w.normalForce = 0f;
                w.suspensionForceDirect = Vector3.zero;
                w.hasSuspensionSam = false;
            }
                Vector3 worldVelAtHit = rb.GetPointVelocity(hit.point);
                float lateralHitVel = wheelObj.InverseTransformDirection(worldVelAtHit).x;

                float lateralFriction = -wheelGripX * lateralVel - 2f * lateralHitVel;
                
                float currentMaxFrictionForce = w.normalForce * coefStaticFriction;
                float lateralForce = lateralFriction * currentMaxFrictionForce * Time.fixedDeltaTime;
                float longitudinalForce = 0f;
                bool handbraking = Keyboard.current != null && Keyboard.current.spaceKey.isPressed;
            if (handbraking)
                w.angularVelocity = 0f;

            float brakeAmount = Mathf.Clamp01(w.braking + (handbraking ? 1f : 0f));
            if (brakeAmount > 0f && Mathf.Abs(w.localVelocity.z) > 0.01f)
                longitudinalForce -= Mathf.Sign(w.localVelocity.z) * brakeAmount * w.brakeStr * currentMaxFrictionForce;
            
            Vector3 totalLocalForce = new Vector3(lateralForce, 0f, longitudinalForce);

                w.slidding = currentMaxFrictionForce > 0f && totalLocalForce.magnitude > currentMaxFrictionForce;
                w.slip = currentMaxFrictionForce > 0f ? totalLocalForce.magnitude / currentMaxFrictionForce : 0f;
                totalLocalForce = Vector3.ClampMagnitude(totalLocalForce, currentMaxFrictionForce);
                totalLocalForce *= w.slidding ? (coefKineticFriction / coefStaticFriction) : 1;

                Vector3 totalWorldForce = wheelObj.TransformDirection(totalLocalForce);
                w.slipDirect = totalWorldForce;

                if (grounded){
                    
                    w.suspensionForceDirect = springDir;

                    rb.AddForceAtPosition(springDir + totalWorldForce, hit.point);
                    
                    wheelObj.position = hit.point + transform.up * w.size;

                    if(w.slidding){

                        //if no skid trail exist, instantiate a new one
                        if(w.skidTrail == null && skidMarkPrefab != null){
                            GameObject skidTrailObj = Instantiate(skidMarkPrefab, transform);
                            skidTrailObj.transform.SetParent(w.wheel.transform);
                            skidTrailObj.transform.localPosition = Vector3.zero;
                            w.skidTrail = skidTrailObj.GetComponent<TrailRenderer>();
                            w.skidTrail.time = 3f;//trail lasts for 10secs
                            w.skidTrail.autodestruct = true;
                            if(w.skidTrail != null)
                            {
                                w.skidTrail.emitting = true;
                            }
                        }
                        else if (w.skidTrail != null){
                            //Continue emitting and updating its position
                            w.skidTrail.emitting = true;
                            w.skidTrail.transform.position = hit.point;
                            //align the skid tail
                            // this projects the weel's forward onto the road planeto preserve skid direction
                            //Now update to real position
                            w.skidTrail.transform.position = hit.point;

                            Vector3 skidDir = Vector3.ProjectOnPlane(w.slipDirect.normalized, hit.normal);
                            if(skidDir.sqrMagnitude < 0.001f)
                                skidDir = Vector3.ProjectOnPlane(wheelObj.forward, hit.normal).normalized;
                            
                            Quaternion flatRot = Quaternion.LookRotation(skidDir, hit.normal)
                                * Quaternion.Euler(90f, 0f, 0f);
                            w.skidTrail.transform.rotation = flatRot;
                        }
                    }
                    else if (w.skidTrail != null && w.skidTrail.emitting){
                        //stop emitting trail
                        w.skidTrail.emitting = false;
                        w.skidTrail.transform.parent = null;
                        Destroy(w.skidTrail.gameObject, w.skidTrail.time);
                        w.skidTrail = null;
                    }
                }
                else{
                    wheelObj.position = w.wheelPosition + transform.up * (w.size - raylen);
                    if(w.skidTrail != null && w.skidTrail.emitting){
                        w.skidTrail.emitting = false;
                        w.skidTrail.transform.parent = null;
                        Destroy(w.skidTrail.gameObject, w.skidTrail.time);
                        w.skidTrail = null;
                    }

                }
                wheelVisual.Rotate(
                    Vector3.right,
                    w.angularVelocity * Mathf.Rad2Deg * Time.fixedDeltaTime,
                    Space.Self
                );
            }
       
        rb.AddForce(transform.forward * userInput.y * driveForce, ForceMode.Force);
        }
}
