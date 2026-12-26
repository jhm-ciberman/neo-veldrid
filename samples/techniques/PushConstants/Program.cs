using SampleBase;

namespace PushConstants;

class Program
{
    public static void Main(string[] args)
    {
        NeoVeldridStartupWindow window = new NeoVeldridStartupWindow("Push Constants");
        PushConstantsApplication pushConstants = new PushConstantsApplication(window);
        window.Run();
    }
}
