using NUnit.Framework;

// Run every test in en-US, the neutral resource language of PieceOfCake.Core,
// so the translations come from the main assembly and do not depend on the
// machine's culture or on a satellite assembly loading.
[assembly: SetCulture("en-US")]
[assembly: SetUICulture("en-US")]
