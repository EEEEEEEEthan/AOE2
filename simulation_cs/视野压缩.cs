using System.IO;

namespace AoeSim;

public sealed partial class SnapshotFrame
{
    private static void WriteVisionStates(BinaryWriter writer, byte[] states)
    {
        writer.Write(states.Length);
        if (states.Length == 0)
        {
            return;
        }
        int runCount = 0;
        for (int index = 0; index < states.Length;)
        {
            byte value = states[index];
            while (index < states.Length && states[index] == value)
            {
                index++;
            }
            runCount++;
        }
        bool useRle = runCount * 5 < states.Length;
        writer.Write(useRle);
        if (!useRle)
        {
            writer.Write(states);
            return;
        }
        writer.Write(runCount);
        for (int index = 0; index < states.Length;)
        {
            byte value = states[index];
            int runStart = index;
            while (index < states.Length && states[index] == value)
            {
                index++;
            }
            writer.Write(value);
            writer.Write(index - runStart);
        }
    }

    private static byte[] ReadVisionStates(BinaryReader reader)
    {
        int length = reader.ReadInt32();
        if (length == 0)
        {
            return System.Array.Empty<byte>();
        }
        if (!reader.ReadBoolean())
        {
            return reader.ReadBytes(length);
        }
        var states = new byte[length];
        int runCount = reader.ReadInt32();
        int offset = 0;
        for (int run = 0; run < runCount; run++)
        {
            byte value = reader.ReadByte();
            int count = reader.ReadInt32();
            System.Array.Fill(states, value, offset, count);
            offset += count;
        }
        return states;
    }
}
