using System;

namespace Project_XNA
{
#if WINDOWS || XBOX
    static class Program
    {
        /// <summary>
        /// The main entry point for the application.
        /// </summary>
        static void Main(string[] args)
        {
            using (MasterControl game = new MasterControl())
            {
                game.Run();
            }
        }
    }
#endif
}

