# Diagnostics

"It didn't work yesterday around noon." These two small classes help me find out why.

- [`CorrelationIdMiddleware`](CorrelationIdMiddleware.cs) gives every request an id and puts it on each log line. The app gets it back too, so it can be sent with a complaint. It has to be the first middleware, or the line with the exception would be the only one without an id.
- [`DatabasePerformanceInterceptor`](DatabasePerformanceInterceptor.cs) logs every query slower than a second. Queries get slow when the table grows, long after the code review.

Query parameters are not logged, because they can be emails and names.
