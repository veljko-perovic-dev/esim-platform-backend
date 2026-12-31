# Two-factor login

ASP.NET Core Identity already checks codes from an authenticator app, but it accepts the same code more than once. Whoever saw it over your shoulder can use it too.

[My provider](CustomAuthenticatorTokenProvider.cs) replaces the built-in one:

- each code works once, and a second attempt goes to the log
- a code is valid for 90 seconds instead of 150

The list of used codes is static. Identity creates a new provider for every request, so with a normal field the list would always be empty. Everything would look fine, and used codes would still pass.

Two requests with the same code at the same moment are covered by `TryAdd`, which checks and saves in one step.
