using System;
using System.Text;

namespace SovereignVector.OrbitalTests
{
    public static class OrbitalSelfTestProgram
    {
        public static int Main()
        {
            Console.OutputEncoding = new UTF8Encoding(false);
            try
            {
                int count = OrbitalSelfTests.RunAll();
                Console.WriteLine("Orbital self-tests passed: " + count + " groups, including 1000 seeded boundary runs.");
                return 0;
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine(exception.ToString());
                return 1;
            }
        }
    }
}
