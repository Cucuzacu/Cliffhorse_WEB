# Cliffhorse Web

A browser port of Notch's Cliffhorse, using wasm and my custom unity compatibility layer. It even has mobile controls!

![screenshot](screenshot.png)

The game's unmodified decompiled C# source(4 kb lol) runs through .NET wasm, with a custom implementation of unity engine APIs and a three.js rendering backend.

And yeah, it doesn't require a 10+ year version of unity, the part of the engine used by Cliffhorse was reimplemented by me!

## Building

Building is straightforward.

On Windows, execute:

```bat
build.bat
```

Now, host the web/ folder as a web server. That's all!

## Cool info

This project includes a custom implementation of the following unity engine APIs:

- Vector3
- Quaternion
- Mathf
- Time
- Input
- GameObject
- Component
- MonoBehaviour
- Transform
- Camera
- Terrain
- Animator
- Rigidbody
- Collider
- SphereCollider
- CharacterController

This focuses on providing the functionality required by Cliffhorse rather than reproducing the entire engine.

## Why, why, why?

The original unity version was too old and it costed money and the license check servers are probably down and im too lazy to pirate it.

And it's fun! I love coding!

## Credits

- **Markus "Notch" Persson** - Original Cliffhorse;
- **Cucuzacu** - Web Port.

This is an unofficial fan-made project and is not affiliated with or endorsed by Notch. Original game assets and intellectual property belong to their respective owners.
