using System.IO;

namespace yetAnotherObfuscator
{
    public static class ResourceHelper
    {
        public static Stream DecryptStream(Stream encrypted, byte key)
        {
            if (encrypted == null)
                return null;

            var result = new MemoryStream();
            try
            {
                int read;
                while ((read = encrypted.ReadByte()) != -1)
                {
                    result.WriteByte((byte)(read ^ key));
                }
            }
            finally
            {
                encrypted.Dispose();
                result.Position = 0;
            }

            return result;
        }
    }
}
