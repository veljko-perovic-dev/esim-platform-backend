# PIN lockout

A PIN is faster than a password, but there are only 10,000 of them. Without a limit, a script goes through all of them in minutes.

After three mistakes [the PIN is locked](PinCodeService.cs) for 5 minutes. Each new mistake makes it longer: 10, 20, 40, 60. If you mistyped, you wait a little. If you are guessing, you end up with one attempt an hour.

- **During the lock even the right PIN is refused.** Otherwise an attacker could keep trying and would know when he got it.
- **The first lock is short on purpose.** Anyone can type a wrong PIN to lock out somebody else, so it shouldn't hurt too much.
- **The PIN belongs to one phone.** On another one it doesn't work.
