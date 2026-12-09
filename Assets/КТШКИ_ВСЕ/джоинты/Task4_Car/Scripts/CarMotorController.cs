using UnityEngine;

public class CarMotorController : MonoBehaviour
{
    public HingeJoint[] wheelJoints;
    public float motorSpeed = 700f;
    public float motorForce = 120f;

    private void FixedUpdate()
    {
        float input = Input.GetAxis("Horizontal");

        for (int i = 0; i < wheelJoints.Length; i++)
        {
            JointMotor motor = wheelJoints[i].motor;
            motor.targetVelocity = input * motorSpeed;
            motor.force = motorForce;
            wheelJoints[i].motor = motor;
            wheelJoints[i].useMotor = true;
        }
    }
}
