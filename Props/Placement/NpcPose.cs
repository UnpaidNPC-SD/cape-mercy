using System.Collections.Generic;
using UnityEngine;

namespace LampOilIsland
{
    // The plain standing pose of the game's modular characters (measured from its shopkeepers): bone path under the figure -> local turn.
    // A copied figure keeps the pose its original had at that moment (arms crossed, hands on the hips), so ours are set to this one.
    internal static class NpcPose
    {
        internal static int Count { get { return Turns.Count; } }

        // returns how many bones were set
        internal static int Stand(Transform body)
        {
            int n = 0;
            foreach (KeyValuePair<string, Quaternion> b in Turns)
            {
                Transform t = body.Find(b.Key);
                if (t == null) continue;
                t.localRotation = b.Value;
                n++;
            }
            return n;
        }

        private static readonly Dictionary<string, Quaternion> Turns = new Dictionary<string, Quaternion>
        {
            { "Root", new Quaternion(0.0000f, -0.0000f, -0.0000f, 1.0000f) },
            { "Root/Hips", new Quaternion(0.4611f, -0.5361f, -0.4611f, 0.5361f) },
            { "Root/Hips/Spine_01", new Quaternion(0.9950f, -0.0997f, 0.0000f, 0.0000f) },
            { "Root/Hips/Spine_01/Spine_02", new Quaternion(0.9952f, -0.0980f, -0.0000f, -0.0000f) },
            { "Root/Hips/Spine_01/Spine_02/Spine_03", new Quaternion(0.9938f, -0.1111f, -0.0000f, -0.0000f) },
            { "Root/Hips/Spine_01/Spine_02/Spine_03/Clavicle_L", new Quaternion(-0.5785f, 0.6325f, -0.3525f, -0.3755f) },
            { "Root/Hips/Spine_01/Spine_02/Spine_03/Clavicle_L/Shoulder_L", new Quaternion(0.1847f, 0.1468f, 0.6373f, 0.7336f) },
            { "Root/Hips/Spine_01/Spine_02/Spine_03/Clavicle_L/Shoulder_L/Elbow_L", new Quaternion(0.0037f, 0.0906f, -0.0411f, 0.9950f) },
            { "Root/Hips/Spine_01/Spine_02/Spine_03/Clavicle_L/Shoulder_L/Elbow_L/Hand_L", new Quaternion(-0.0000f, -0.0358f, 0.0000f, 0.9994f) },
            { "Root/Hips/Spine_01/Spine_02/Spine_03/Clavicle_L/Shoulder_L/Elbow_L/Hand_L/Finger_01", new Quaternion(-0.0025f, -0.0439f, 0.0565f, 0.9974f) },
            { "Root/Hips/Spine_01/Spine_02/Spine_03/Clavicle_L/Shoulder_L/Elbow_L/Hand_L/Finger_01/Finger_02", new Quaternion(0.0086f, 0.0177f, 0.3337f, 0.9425f) },
            { "Root/Hips/Spine_01/Spine_02/Spine_03/Clavicle_L/Shoulder_L/Elbow_L/Hand_L/Finger_01/Finger_02/Finger_03", new Quaternion(-0.0181f, -0.0715f, 0.0925f, 0.9930f) },
            { "Root/Hips/Spine_01/Spine_02/Spine_03/Clavicle_L/Shoulder_L/Elbow_L/Hand_L/Finger_01/Finger_02/Finger_03/Finger_04", new Quaternion(0.0166f, 0.0965f, -0.1691f, 0.9807f) },
            { "Root/Hips/Spine_01/Spine_02/Spine_03/Clavicle_L/Shoulder_L/Elbow_L/Hand_L/IndexFinger_01", new Quaternion(0.0003f, 0.0658f, 0.0043f, 0.9978f) },
            { "Root/Hips/Spine_01/Spine_02/Spine_03/Clavicle_L/Shoulder_L/Elbow_L/Hand_L/IndexFinger_01/IndexFinger_02", new Quaternion(-0.0029f, -0.0104f, 0.2619f, 0.9650f) },
            { "Root/Hips/Spine_01/Spine_02/Spine_03/Clavicle_L/Shoulder_L/Elbow_L/Hand_L/IndexFinger_01/IndexFinger_02/IndexFinger_03", new Quaternion(-0.0180f, -0.0196f, 0.5105f, 0.8595f) },
            { "Root/Hips/Spine_01/Spine_02/Spine_03/Clavicle_L/Shoulder_L/Elbow_L/Hand_L/IndexFinger_01/IndexFinger_02/IndexFinger_03/IndexFinger_04", new Quaternion(-0.0045f, -0.0280f, -0.1591f, 0.9869f) },
            { "Root/Hips/Spine_01/Spine_02/Spine_03/Clavicle_L/Shoulder_L/Elbow_L/Hand_L/Thumb_01", new Quaternion(0.0255f, 0.2768f, 0.0880f, 0.9565f) },
            { "Root/Hips/Spine_01/Spine_02/Spine_03/Clavicle_L/Shoulder_L/Elbow_L/Hand_L/Thumb_01/Thumb_02", new Quaternion(-0.0399f, -0.1178f, 0.1416f, 0.9821f) },
            { "Root/Hips/Spine_01/Spine_02/Spine_03/Clavicle_L/Shoulder_L/Elbow_L/Hand_L/Thumb_01/Thumb_02/Thumb_03", new Quaternion(-0.0364f, -0.1520f, -0.2300f, 0.9606f) },
            { "Root/Hips/Spine_01/Spine_02/Spine_03/Clavicle_R", new Quaternion(0.6325f, 0.5785f, 0.3755f, -0.3525f) },
            { "Root/Hips/Spine_01/Spine_02/Spine_03/Clavicle_R/Shoulder_R", new Quaternion(0.1924f, 0.1389f, 0.6421f, 0.7290f) },
            { "Root/Hips/Spine_01/Spine_02/Spine_03/Clavicle_R/Shoulder_R/Elbow_R", new Quaternion(0.0057f, 0.1390f, -0.0409f, 0.9894f) },
            { "Root/Hips/Spine_01/Spine_02/Spine_03/Clavicle_R/Shoulder_R/Elbow_R/Hand_R", new Quaternion(-0.0000f, -0.0358f, -0.0000f, 0.9994f) },
            { "Root/Hips/Spine_01/Spine_02/Spine_03/Clavicle_R/Shoulder_R/Elbow_R/Hand_R/Finger_01 1", new Quaternion(-0.0081f, -0.0432f, 0.1851f, 0.9817f) },
            { "Root/Hips/Spine_01/Spine_02/Spine_03/Clavicle_R/Shoulder_R/Elbow_R/Hand_R/Finger_01 1/Finger_02 1", new Quaternion(0.0026f, 0.0195f, 0.0213f, 0.9996f) },
            { "Root/Hips/Spine_01/Spine_02/Spine_03/Clavicle_R/Shoulder_R/Elbow_R/Hand_R/Finger_01 1/Finger_02 1/Finger_03 1", new Quaternion(-0.0391f, -0.0626f, 0.3906f, 0.9176f) },
            { "Root/Hips/Spine_01/Spine_02/Spine_03/Clavicle_R/Shoulder_R/Elbow_R/Hand_R/Finger_01 1/Finger_02 1/Finger_03 1/Finger_04 1", new Quaternion(0.0166f, 0.0965f, -0.1691f, 0.9807f) },
            { "Root/Hips/Spine_01/Spine_02/Spine_03/Clavicle_R/Shoulder_R/Elbow_R/Hand_R/IndexFinger_01 1", new Quaternion(0.0003f, 0.0658f, 0.0043f, 0.9978f) },
            { "Root/Hips/Spine_01/Spine_02/Spine_03/Clavicle_R/Shoulder_R/Elbow_R/Hand_R/IndexFinger_01 1/IndexFinger_02 1", new Quaternion(-0.0036f, -0.0102f, 0.3285f, 0.9445f) },
            { "Root/Hips/Spine_01/Spine_02/Spine_03/Clavicle_R/Shoulder_R/Elbow_R/Hand_R/IndexFinger_01 1/IndexFinger_02 1/IndexFinger_03 1", new Quaternion(-0.0069f, -0.0257f, 0.0570f, 0.9980f) },
            { "Root/Hips/Spine_01/Spine_02/Spine_03/Clavicle_R/Shoulder_R/Elbow_R/Hand_R/IndexFinger_01 1/IndexFinger_02 1/IndexFinger_03 1/IndexFinger_04 1", new Quaternion(-0.0045f, -0.0280f, -0.1591f, 0.9869f) },
            { "Root/Hips/Spine_01/Spine_02/Spine_03/Clavicle_R/Shoulder_R/Elbow_R/Hand_R/Thumb_01 1", new Quaternion(0.0255f, 0.2768f, 0.0880f, 0.9565f) },
            { "Root/Hips/Spine_01/Spine_02/Spine_03/Clavicle_R/Shoulder_R/Elbow_R/Hand_R/Thumb_01 1/Thumb_02 1", new Quaternion(-0.0399f, -0.1178f, 0.1416f, 0.9821f) },
            { "Root/Hips/Spine_01/Spine_02/Spine_03/Clavicle_R/Shoulder_R/Elbow_R/Hand_R/Thumb_01 1/Thumb_02 1/Thumb_03 1", new Quaternion(-0.0364f, -0.1520f, -0.2300f, 0.9606f) },
            { "Root/Hips/Spine_01/Spine_02/Spine_03/Neck", new Quaternion(0.0000f, 0.0000f, 0.0417f, 0.9991f) },
            { "Root/Hips/Spine_01/Spine_02/Spine_03/Neck/Head", new Quaternion(0.4586f, -0.5382f, 0.4586f, 0.5382f) },
            { "Root/Hips/UpperLeg_L", new Quaternion(-0.7059f, 0.0418f, -0.0642f, 0.7042f) },
            { "Root/Hips/UpperLeg_L/LowerLeg_L", new Quaternion(0.7386f, 0.0236f, -0.0079f, 0.6737f) },
            { "Root/Hips/UpperLeg_L/LowerLeg_L/Ankle_L", new Quaternion(0.8577f, 0.5072f, 0.0398f, -0.0745f) },
            { "Root/Hips/UpperLeg_L/LowerLeg_L/Ankle_L/Ball_L", new Quaternion(0.0000f, 0.0000f, -0.2700f, 0.9629f) },
            { "Root/Hips/UpperLeg_L/LowerLeg_L/Ankle_L/Ball_L/Toes_L", new Quaternion(-0.0000f, -0.7071f, -0.0000f, 0.7071f) },
            { "Root/Hips/UpperLeg_R", new Quaternion(0.0418f, 0.7059f, -0.7042f, -0.0642f) },
            { "Root/Hips/UpperLeg_R/LowerLeg_R", new Quaternion(0.7386f, 0.0236f, -0.0079f, 0.6737f) },
            { "Root/Hips/UpperLeg_R/LowerLeg_R/Ankle_R", new Quaternion(0.8577f, 0.5072f, 0.0398f, -0.0745f) },
            { "Root/Hips/UpperLeg_R/LowerLeg_R/Ankle_R/Ball_R", new Quaternion(-0.0000f, 0.0000f, -0.2700f, 0.9629f) },
            { "Root/Hips/UpperLeg_R/LowerLeg_R/Ankle_R/Ball_R/Toes_R", new Quaternion(0.0000f, -0.7071f, 0.0000f, 0.7071f) },
        };
    }
}
