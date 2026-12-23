using CompanionFixture;

using var app = new WordCounter();
Console.WriteLine("Local word counter · Synthetic test only");
Console.WriteLine("Copy this pairing address into My Agents → Connect app");
Console.WriteLine(app.Address);
try
{
    await app.RunAsync(code => Console.WriteLine($"Pair within two minutes using {code}"));
}
catch (Exception) { Console.WriteLine("Connection ended. Start the example again to pair."); }
