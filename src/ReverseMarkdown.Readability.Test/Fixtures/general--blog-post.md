---
title: Five Caching Strategies That Actually Work
author: Priya Raman
site: The Example Blog
published: 2026-03-14T09:30:00Z
language: en
description: A practical tour of five caching strategies, with the trade-offs of each.
image: https://blog.example.com/images/caching-cover.png
domain: blog.example.com
source: Candidate
words: 270
---

Caching is the cheapest performance win most applications never fully use. Done well, it cuts latency, reduces load on your database, and makes traffic spikes boring. Done badly, it serves stale data and hides bugs for weeks.

This post walks through five strategies, in the order I usually reach for them, with the trade-offs that decide between them.

## 1\. Cache-aside

The application checks the cache first, and on a miss it reads from the database and writes the result back. It is simple, it fails safe, and it only caches what is actually requested.

```csharp
var value = await cache.GetAsync(key);
if (value is null)
{
    value = await db.LoadAsync(key);
    await cache.SetAsync(key, value, TimeSpan.FromMinutes(5));
}
```

## 2\. Write-through

Every write goes to the cache and the database together, so reads are always warm. The cost is slower writes, and a cache full of data nobody reads.

![Writes update both stores before returning.](https://blog.example.com/images/write-through.png)

## 3\. Expiry with jitter

Fixed expiry times make every key expire at once after a deploy. Adding a little randomness, say plus or minus ten percent, spreads the reloads out and protects the database.

## 4\. Request coalescing

When a popular key expires, hundreds of requests can miss at the same moment. Coalescing lets one request rebuild the value while the others wait for it, which turns a stampede into a single query.

## 5\. Negative caching

Cache the fact that something does not exist, briefly. Lookups for missing records are often the most expensive ones, because nothing stops them from reaching the database.

Start with cache-aside, add jitter early, and reach for the others when your metrics tell you to. For more, see [measuring latency properly](https://blog.example.com/2025/11/measuring-latency).
