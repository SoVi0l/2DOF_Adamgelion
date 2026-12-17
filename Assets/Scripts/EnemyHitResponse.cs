using UnityEngine;

// Side is measured in the cabin's frame, not the independently tracked headset.
public static class EnemyHitResponse
{
    public enum Side { Front, Back, Left, Right }

    public static Side GetSide(Transform player, Vector3 attackerPosition)
    {
        Vector3 direction = Vector3.ProjectOnPlane(attackerPosition - player.position, Vector3.up);
        Vector3 forward = Vector3.ProjectOnPlane(player.forward, Vector3.up).normalized;
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        float front = Vector3.Dot(direction, forward);
        float lateral = Vector3.Dot(direction, right);
        if (Mathf.Abs(front) >= Mathf.Abs(lateral))
            return front >= 0f ? Side.Front : Side.Back;
        return lateral >= 0f ? Side.Right : Side.Left;
    }

    public static int ChooseBodyPart(Side side)
    {
        if (side == Side.Left) return Random.Range(0, 2) == 0 ? 1 : 3;
        if (side == Side.Right) return Random.Range(0, 2) == 0 ? 2 : 4;
        int choice = Random.Range(0, 5);
        return choice == 0 ? (side == Side.Front ? 5 : 0) : choice;
    }

    // Positive pitch leans forward; positive roll leans left (existing platform convention).
    public static Vector2 GetTilt(Side side, int bodyPart)
    {
        switch (side)
        {
            case Side.Front:
                switch (bodyPart)
                {
                    case 5: return new Vector2(-15f, 0f);
                    case 1: return new Vector2(-15f, -10f);
                    case 2: return new Vector2(-15f, 10f);
                    case 3: return new Vector2(-15f, 15f);
                    case 4: return new Vector2(-15f, -15f);
                }
                break;
            case Side.Back:
                switch (bodyPart)
                {
                    case 0: return new Vector2(15f, 0f);
                    case 1: return new Vector2(10f, -15f);
                    case 2: return new Vector2(10f, 15f);
                    case 3: return new Vector2(15f, 10f);
                    case 4: return new Vector2(15f, -10f);
                }
                break;
            case Side.Left:
                if (bodyPart == 1 || bodyPart == 3) return new Vector2(0f, -15f);
                break;
            case Side.Right:
                if (bodyPart == 2 || bodyPart == 4) return new Vector2(0f, 15f);
                break;
        }
        return Vector2.zero;
    }
}
