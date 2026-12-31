# Company accounts

Companies buy eSIMs for their employees. One person can be in several companies, so the role belongs to the membership and not to the user. Otherwise an admin in one company would be an admin everywhere.

The tricky part is [when someone leaves](OrganisationMembershipService.cs):

- If they are still in another company, only this membership is removed, and the oldest of the others becomes the default.
- If this was the last one, the account is closed and the saved logins stop working.

All of it is one transaction. If the server stopped halfway, someone without a company could still have an active account.

[Company rules](OrganizationPolicyProvider.cs) for phones and PINs are cached for half an hour. When an admin changes them, the cache is cleared right away, because a stricter rule can't wait.
