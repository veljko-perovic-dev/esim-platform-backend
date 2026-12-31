# Three databases

Business data, accounts and logs each have their own PostgreSQL database. Whoever can read orders can't reach the passwords, and years of logs don't slow down every backup.

The price is that SQL can't join them. When an admin wants all orders of the company, the orders are in one database and the employees in another.

So there are [two steps](OrganisationOrderQueries.cs): first read the ids of the employees, then search the orders by them. Filtering and paging stay in the database, and the API never loads more than one page.

The company id is in the URL, where anyone can change it. That's why [the endpoint](GetOrganisationOrdersEndpoint.cs) compares it with the one in the token.
