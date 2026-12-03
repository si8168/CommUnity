# CommUnity tests

Run the C# tests from the solution root:

```powershell
dotnet test .\CommUnity.Tests\CommUnity.Tests.csproj
```

The HTTP tests use the app's Tailscale API address by default, including in Visual Studio Test Explorer. They create and delete test records, may notify real users, and leave report deletion markers and audit history. `COMMUNITY_TEST_API_URL` can override the address when needed.
