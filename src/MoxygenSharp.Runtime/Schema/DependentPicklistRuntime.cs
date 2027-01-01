namespace Apex.System;

internal static class DependentPicklistRuntime
{
    public static string EncodeValidFor(List<int> indexes, int controllerCount)
    {
        if (controllerCount <= 0)
        {
            return Convert.ToBase64String(Array.Empty<byte>());
        }

        var bytes = new byte[(controllerCount + 7) / 8];
        if (indexes != null)
        {
            foreach (var index in indexes)
            {
                if (index < 0 || index >= controllerCount)
                {
                    continue;
                }

                bytes[index >> 3] |= (byte)(0x80 >> (index % 8));
            }
        }

        return Convert.ToBase64String(bytes);
    }
}
