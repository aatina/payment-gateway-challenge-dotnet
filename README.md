# Instructions for candidates

This is the .NET version of the Payment Gateway challenge. If you haven't already read this [README.md](https://github.com/cko-recruitment/) on the details of this exercise, please do so now. 

## Template structure
```
src/
    PaymentGateway.Api - a skeleton ASP.NET Core Web API
test/
    PaymentGateway.Api.Tests - an empty xUnit test project
imposters/ - contains the bank simulator configuration. Don't change this

.editorconfig - don't change this. It ensures a consistent set of rules for submissions when reformatting code
docker-compose.yml - configures the bank simulator
PaymentGateway.sln
```

Feel free to change the structure of the solution, use a different test library etc.

## Bank authorization failures

If the gateway cannot obtain a valid authorization decision from the bank, `POST /api/payments` returns `502 Bad Gateway` with the title “The payment could not be processed by the bank.” The 502 identifies the bank as the upstream dependency that failed. The gateway logs the exception, failure reason, trace ID, and duration of the bank call for diagnosis.

A bank decline is a valid authorization decision. The gateway stores the payment and returns `200 OK` with payment status `Declined`.

## Bank simulator test

The default test run skips the end-to-end test. To run it from PowerShell, start the repository's Mountebank simulator on port 8080 and enable the test for this shell.

```powershell
docker compose up -d bank_simulator
$env:RUN_MOUNTEBANK_E2E = '1'
dotnet test PaymentGateway.sln --filter "Category=E2E"
```

After the run, use `Remove-Item Env:RUN_MOUNTEBANK_E2E` to clear the opt-in and `docker compose stop bank_simulator` to stop the simulator.
