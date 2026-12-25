namespace DS4Windows;

// One monitor per exact physical/virtual binding. Idle games, interface
// resets, a single delayed callback and deliberately disabled output must
// never cause a restart. Repeated attempts back off up to once per minute.
internal sealed class BluetoothGripRecovery
{
    private int consecutiveStalls, cooldown, retries, healthy;

    internal bool Observe(bool enabled, long incoming, long presented)
    {
        if (cooldown > 0) cooldown--;
        if (!enabled || incoming < 10 || presented != 0)
        {
            consecutiveStalls = 0;
            if (enabled && presented > 0)
            {
                if (++healthy >= 10) retries = cooldown = 0;
            }
            else healthy = 0;
            return false;
        }

        healthy = 0;
        if (cooldown > 0 || ++consecutiveStalls < 2) return false;
        consecutiveStalls = 0;
        cooldown = retries switch { 0 => 5, 1 => 15, _ => 60 };
        if (retries < 2) retries++;
        return true;
    }
}
