# Resilient API Playground

A .NET resilience playground that simulates real-world failures to demonstrate retry, timeout, circuit breaker, and rate limiting in practice.

## Overview

This project was built to explore how distributed systems behave under failure scenarios.

It includes an unstable downstream service that randomly:
- Returns HTTP 500 errors
- Delays responses
- Causes timeouts

The client API consumes this service using different resilience strategies to demonstrate how each approach behaves.

## Modes

### NoResilience

No protection is applied.

- Requests go directly to the downstream service
- Failures propagate immediately
- Slow responses are not controlled

This represents the default behavior in many systems.

---

### RetryOnly

Retry with exponential backoff (and jitter).

- Transient failures may recover
- Requests may take longer due to retries
- Does not prevent overload if the service remains unstable

---

### FullResilience

Full resilience pipeline:

- Retry (with backoff and jitter)
- Timeout (per attempt and global)
- Circuit Breaker
- Rate Limiter

Behavior:

- Attempts to recover from transient failures
- Cancels slow requests
- Stops calling the downstream service when failure rate is high
- Returns fallback responses quickly
- Recovers automatically when the service becomes healthy again

## How it works

The unstable service introduces random failures and delays.

The client API uses multiple named HttpClients with different resilience configurations:

- NoResilience
- RetryOnly
- FullResilience

You can switch between modes at runtime.

## Running the project

Start the unstable service:


cd src/Api.UnstableService
dotnet run


Start the client API:


cd src/Api.Client
dotnet run


## Endpoints

Switch mode:


GET http://localhost:5000/mode/no-resilience

GET http://localhost:5000/mode/retry-only

GET http://localhost:5000/mode/full-resilience

GET http://localhost:5000/mode


Call the API:


GET http://localhost:5000/data


## Testing

Run multiple requests:


1..20 | % { curl http://localhost:5000/data
 | select -ExpandProperty Content }


## What to observe

- Retry recovering transient failures
- Increased latency when retries happen
- Timeouts preventing long waits
- Circuit breaker opening after repeated failures
- Fast fallback responses when the circuit is open
- Automatic recovery after the break duration

## Key concepts

- Retry helps recover from temporary failures
- Timeout prevents hanging requests
- Circuit breaker avoids unnecessary load on failing services
- Rate limiting protects downstream systems
- Jitter prevents retry spikes (thundering herd problem)

## Goal

The goal of this project is not to avoid failures, but to handle them properly.

A resilient system:
- Tries to recover
- Stops when necessary
- Recovers when possible
