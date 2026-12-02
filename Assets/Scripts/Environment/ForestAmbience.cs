using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Random = UnityEngine.Random;

// El aire del bosque: luciérnagas repartidas entre los árboles y hojas que caen por todos lados,
// unas pocas de cada copa y otras sueltas que trae la brisa. Solo se mueve lo que está cerca de la cámara
public class ForestAmbience : MonoBehaviour
{
    [Tooltip("Grupo cuyos hijos son los árboles por donde se camina")]
    [SerializeField] private Transform grove;
    [Tooltip("Árboles de las laderas, para algunas luces a lo lejos")]
    [SerializeField] private Transform backdrop;
    [Tooltip("Cambiarla reparte todo de otra manera")]
    [SerializeField] private int seed = 7;

    [Header("Luciérnagas")]
    [SerializeField] private Material fireflyMaterial;
    [Tooltip("Cuántos árboles tienen un grupito cerca")]
    [SerializeField, Range(0f, 1f)] private float clusterChance = 0.3f;
    [SerializeField] private Vector2Int clusterSize = new Vector2Int(2, 5);
    [Tooltip("Cuántos árboles suman una suelta en el claro de al lado")]
    [SerializeField, Range(0f, 1f)] private float strayChance = 0.3f;
    [Tooltip("Cuántos árboles de las laderas suman una luz a lo lejos")]
    [SerializeField, Range(0f, 1f)] private float backdropChance = 0.1f;
    [SerializeField] private Vector2 fireflySize = new Vector2(1.1f, 2.1f);
    [Tooltip("Cuánto se apartan de su lugar")]
    [SerializeField] private Vector3 wanderRange = new Vector3(2.6f, 1.3f, 2.6f);
    [SerializeField] private float wanderSpeed = 0.11f;
    [SerializeField] private Color[] fireflyColors =
    {
        new Color(1f, 0.82f, 0.38f), new Color(1f, 0.9f, 0.55f),
        new Color(0.78f, 1f, 0.48f), new Color(0.55f, 0.95f, 0.85f)
    };
    [Tooltip("Cuánto se ven de día. De noche se ven del todo")]
    [SerializeField, Range(0f, 1f)] private float dayStrength = 0.7f;
    [SerializeField] private float fireflyDistance = 220f;

    [Header("Zonas")]
    [Tooltip("Cada lugar con su propio color de luciérnagas, y motas que solo tiene él")]
    [SerializeField] private ZoneMotes[] zoneMotes;

    [Header("Hojas")]
    [SerializeField] private Material leafMaterial;
    [Tooltip("Hojas en el aire por cada árbol del bosque")]
    [SerializeField, Min(0)] private int leavesPerTree = 7;
    [Tooltip("Hojas en el aire por cada frutal, de los que aparecen al jugar")]
    [SerializeField, Min(0)] private int leavesPerFruitTree = 3;
    [Tooltip("Hojas sueltas repartidas parejo alrededor de la cámara, también en los claros")]
    [SerializeField, Min(0)] private int looseLeaves = 300;
    [Tooltip("Hasta qué distancia de la cámara caen")]
    [SerializeField] private float leafDistance = 100f;
    [Tooltip("Techo de la casa: ahí abajo no caen hojas")]
    [SerializeField] private Renderer shelter;
    [SerializeField] private Vector2 leafSize = new Vector2(0.65f, 1.15f);
    [SerializeField] private Vector2 fallSpeed = new Vector2(1.1f, 2.4f);
    [Tooltip("Cuánto se mecen de lado a lado")]
    [SerializeField] private float sway = 1.7f;
    [Tooltip("Brisa que las empuja a todas")]
    [SerializeField] private Vector2 breeze = new Vector2(0.7f, 0.35f);
    [SerializeField] private Color[] leafColors =
    {
        new Color(0.62f, 0.76f, 0.34f), new Color(0.76f, 0.82f, 0.4f),
        new Color(0.95f, 0.8f, 0.42f), new Color(0.9f, 0.64f, 0.34f),
        new Color(0.55f, 0.68f, 0.32f)
    };
    [Tooltip("Cuánta luz tienen de noche y de día")]
    [SerializeField, Range(0f, 1f)] private float leafNightLight = 0.55f;
    [SerializeField, Range(0f, 1f)] private float leafDayLight = 0.8f;

    [Header("Zonas con pocas hojas")]
    [Tooltip("Lugares donde los árboles y la brisa sueltan menos hojas, para que no se llene la pantalla")]
    [SerializeField] private LeafZone[] sparseLeafZones =
    {
        new LeafZone { label = "Hadas", center = new Vector2(-205f, 42f), radius = 100f, treeLeaves = 0.15f, looseLeaves = 0.2f }
    };

    [System.Serializable]
    private class LeafZone
    {
        public string label;
        [Tooltip("Centro en el mapa (x, z)")]
        public Vector2 center;
        public float radius = 100f;
        [Tooltip("Qué parte de las hojas de cada árbol de la zona se conserva")]
        [Range(0f, 1f)] public float treeLeaves = 0.2f;
        [Tooltip("Qué parte de las hojas sueltas se ve dentro de la zona")]
        [Range(0f, 1f)] public float looseLeaves = 0.25f;
    }

    [System.Serializable]
    private class ZoneMotes
    {
        public string label;
        [Tooltip("Centro en el mapa (x, z)")]
        public Vector2 center;
        public float radius = 40f;
        [Tooltip("Cuántas motas propias tiene la zona, además de las del bosque")]
        [Min(0)] public int count = 30;
        [Tooltip("Alto sobre el suelo o sobre el agua")]
        public Vector2 height = new Vector2(0.6f, 4f);
        [Tooltip("Altura del agua: las motas no bajan de ahí. Muy baja si no hay agua")]
        public float waterLevel = -1000f;
        [Tooltip("Qué parte de las luciérnagas del bosque que caen dentro toman estos colores")]
        [Range(0f, 1f)] public float recolor = 1f;
        [Tooltip("Tamaño respecto de las del bosque")]
        [Min(0.1f)] public float size = 1.15f;
        public Color[] colors;
    }

    private struct Tree
    {
        public Vector3 Base;
        public float Radius;
        public float Height;
    }

    private struct Firefly
    {
        public Vector3 Home;
        public float Size;
        public float Seed;
        public Color Color;
    }

    private struct Leaf
    {
        public Vector3 Position;
        public float Speed;
        public float Size;
        public float Phase;
        public float Turn;
        public float Age;
        public float Rest;
        public Color Color;
        public bool Alive;
    }

    // Un árbol con las hojas que suelta. Dormido mientras queda lejos
    private class Source
    {
        public Tree Tree;
        public Leaf[] Leaves;
        public bool Asleep = true;
    }

    // Segundos que tarda una hoja en aparecer, y los que se queda en el suelo antes de irse
    private const float LeafFadeIn = 0.8f;
    private const float LeafFadeOut = 1.2f;
    // Por debajo de este alto es un arbusto o un tocón
    private const float TreeHeight = 11f;

    private readonly List<Tree> trees = new List<Tree>();
    private readonly List<Source> sources = new List<Source>();
    private Firefly[] fireflies;
    private Leaf[] loose;
    private ParticleSystem fireflySystem;
    private ParticleSystem leafSystem;
    private ParticleSystem.Particle[] fireflyParticles;
    private ParticleSystem.Particle[] leafParticles;
    private Terrain terrain;
    private bool leavesReady;

    private void Start()
    {
        terrain = Terrain.activeTerrain;

        // El reparto no depende del azar del juego ni lo cambia
        Random.State previous = Random.state;
        Random.InitState(seed);
        PlaceFireflies();
        Random.state = previous;

        fireflySystem = CreateSystem("Luciernagas", fireflyMaterial, fireflies.Length, ParticleSystemSortMode.None);
        fireflyParticles = new ParticleSystem.Particle[fireflies.Length];
    }

    private void LateUpdate()
    {
        Camera view = Camera.main;
        if (view == null) return;
        if (!leavesReady) PrepareLeaves();

        Vector3 eye = view.transform.position;
        float daylight = GameProgressManager.Instance != null ? GameProgressManager.Instance.NightProgress : 1f;

        MoveFireflies(eye, Mathf.Lerp(1f, dayStrength, daylight));
        MoveLeaves(eye, Mathf.Lerp(leafNightLight, leafDayLight, daylight));
    }

    private void PlaceFireflies()
    {
        var places = new List<Firefly>();

        foreach (Transform child in grove)
        {
            if (!TryMeasure(child, out Tree tree)) continue;
            trees.Add(tree);

            if (Random.value < clusterChance)
            {
                // Un grupito de un solo lado del árbol, casi todas bajas
                float side = Random.value * Mathf.PI * 2f;
                int count = Random.Range(clusterSize.x, clusterSize.y);

                for (int i = 0; i < count; i++)
                {
                    float reach = tree.Radius * Random.Range(0.45f, 1.25f);
                    float height = Mathf.Lerp(2.4f, 13f, Mathf.Pow(Random.value, 1.5f));
                    places.Add(CreateFirefly(Around(tree.Base, side + Random.Range(-0.9f, 0.9f), reach), height, 1f));
                }
            }

            if (Random.value < strayChance)
            {
                Vector3 point = Around(tree.Base, Random.value * Mathf.PI * 2f, tree.Radius + Random.Range(4f, 18f));
                places.Add(CreateFirefly(point, Random.Range(2.6f, 9f), 1f));
            }
        }

        if (backdrop != null)
        {
            foreach (Transform child in backdrop)
            {
                if (Random.value > backdropChance || !TryMeasure(child, out Tree tree)) continue;

                Vector3 point = Around(tree.Base, Random.value * Mathf.PI * 2f, tree.Radius * Random.Range(0.6f, 1.3f));
                places.Add(CreateFirefly(point, Random.Range(4f, 18f), 1.5f));
            }
        }

        AddZones(places);
        fireflies = places.ToArray();
    }

    // Cada lugar tiene su color: las luciérnagas que caen dentro lo toman y suma motas propias
    private void AddZones(List<Firefly> places)
    {
        if (zoneMotes == null) return;

        foreach (ZoneMotes zone in zoneMotes)
        {
            if (zone.colors == null || zone.colors.Length == 0) continue;
            float limit = zone.radius * zone.radius;

            for (int i = 0; i < places.Count; i++)
            {
                Firefly firefly = places[i];
                Vector2 flat = new Vector2(firefly.Home.x - zone.center.x, firefly.Home.z - zone.center.y);
                if (flat.sqrMagnitude > limit || Random.value > zone.recolor) continue;

                firefly.Color = zone.colors[Random.Range(0, zone.colors.Length)];
                places[i] = firefly;
            }

            for (int i = 0; i < zone.count; i++)
            {
                Vector2 spot = zone.center + Random.insideUnitCircle * zone.radius;
                Vector3 point = new Vector3(spot.x, 0f, spot.y);
                point.y = Mathf.Max(GroundAt(point), zone.waterLevel) + Random.Range(zone.height.x, zone.height.y);

                places.Add(new Firefly
                {
                    Home = point,
                    Size = Random.Range(fireflySize.x, fireflySize.y) * zone.size,
                    Seed = Random.value * 100f,
                    Color = zone.colors[Random.Range(0, zone.colors.Length)]
                });
            }
        }
    }

    private Firefly CreateFirefly(Vector3 point, float height, float scale)
    {
        point.y = GroundAt(point) + height;
        return new Firefly
        {
            Home = point,
            Size = Random.Range(fireflySize.x, fireflySize.y) * scale,
            Seed = Random.value * 100f,
            Color = fireflyColors[Random.Range(0, fireflyColors.Length)]
        };
    }

    private void MoveFireflies(Vector3 eye, float strength)
    {
        float time = Time.time * wanderSpeed;
        float limit = fireflyDistance * fireflyDistance;
        int count = 0;

        foreach (Firefly firefly in fireflies)
        {
            float distance = (firefly.Home - eye).sqrMagnitude;
            if (distance > limit) continue;

            float s = firefly.Seed;
            Vector3 wander = new Vector3(Noise(s, time), Noise(s + 17f, time * 1.4f), Noise(s + 41f, time));
            Vector3 position = firefly.Home + Vector3.Scale(wander, wanderRange);

            // Cada una se enciende y se apaga a su ritmo, sin cortes
            float pulse = Mathf.Sin(Time.time * (0.7f + s % 1f * 1.1f) + s) * 0.5f + 0.5f;
            float light = Mathf.Lerp(0.15f, 1f, pulse * pulse * (3f - 2f * pulse));
            // Se desvanecen en el borde y cuando quedan pegadas a la cámara
            float edge = Mathf.Clamp01((1f - Mathf.Sqrt(distance) / fireflyDistance) * 4f);
            float close = Mathf.Clamp01(((position - eye).magnitude - 5f) / 14f);

            Color color = firefly.Color;
            color.a = light * edge * close * strength;

            Set(ref fireflyParticles[count++], position, Vector3.one * (firefly.Size * Mathf.Lerp(0.75f, 1.1f, light)), 0f, color);
        }

        fireflySystem.SetParticles(fireflyParticles, count);
    }

    // Va en el primer cuadro: los frutales recién existen cuando todos los generadores terminaron
    private void PrepareLeaves()
    {
        leavesReady = true;

        foreach (Tree tree in trees) AddSource(tree, leavesPerTree);

        foreach (RandomVisualVariant planted in FindObjectsByType<RandomVisualVariant>(FindObjectsSortMode.None))
        {
            if (TryMeasure(planted.transform, out Tree tree)) AddSource(tree, leavesPerFruitTree);
        }

        loose = new Leaf[looseLeaves];

        int capacity = looseLeaves;
        foreach (Source source in sources) capacity += source.Leaves.Length;

        leafSystem = CreateSystem("Hojas", leafMaterial, capacity, ParticleSystemSortMode.Distance);
        leafParticles = new ParticleSystem.Particle[capacity];
    }

    private void AddSource(Tree tree, int count)
    {
        count = Mathf.RoundToInt(count * SparseFactor(tree.Base, false));
        if (count <= 0) return;

        sources.Add(new Source { Tree = tree, Leaves = new Leaf[count] });
    }

    // 1 fuera de las zonas con pocas hojas; dentro, la parte que se conserva
    private float SparseFactor(Vector3 position, bool loose)
    {
        if (sparseLeafZones == null) return 1f;

        float factor = 1f;
        foreach (LeafZone zone in sparseLeafZones)
        {
            if (Flat(position, new Vector3(zone.center.x, 0f, zone.center.y)) > zone.radius) continue;
            factor = Mathf.Min(factor, loose ? zone.looseLeaves : zone.treeLeaves);
        }

        return factor;
    }

    private void MoveLeaves(Vector3 eye, float light)
    {
        float delta = Time.deltaTime;
        // La brisa va y viene en ráfagas suaves
        Vector2 wind = breeze * Mathf.Lerp(0.2f, 2.2f, Mathf.PerlinNoise(Time.time * 0.09f, 0.5f));
        int count = 0;

        foreach (Source source in sources)
        {
            if (Flat(source.Tree.Base, eye) > leafDistance)
            {
                source.Asleep = true;
                continue;
            }

            for (int i = 0; i < source.Leaves.Length; i++)
            {
                ref Leaf leaf = ref source.Leaves[i];
                // Al acercarse, el árbol ya tiene sus hojas a mitad de camino
                if (source.Asleep || !leaf.Alive) leaf = DropFromTree(source.Tree, source.Asleep);

                Fall(ref leaf, delta, wind);
                Draw(leaf, eye, light, ref count);
            }

            source.Asleep = false;
        }

        for (int i = 0; i < loose.Length; i++)
        {
            ref Leaf leaf = ref loose[i];
            // La primera vez ya están a cualquier altura; después entran desde arriba
            if (!leaf.Alive) leaf = DropLoose(eye, leaf.Size <= 0f);

            Fall(ref leaf, delta, wind);
            KeepAround(ref leaf, eye);

            // Cada hoja suelta tiene un número fijo: dentro de una zona con pocas hojas solo se ve una parte
            if (leaf.Phase * 0.618f % 1f > SparseFactor(leaf.Position, true)) continue;
            Draw(leaf, eye, light, ref count);
        }

        leafSystem.SetParticles(leafParticles, count);
    }

    private Leaf DropFromTree(Tree tree, bool midAir)
    {
        Vector2 offset = Random.insideUnitCircle * tree.Radius;
        Vector3 position = tree.Base + new Vector3(offset.x, 0f, offset.y);
        float crown = tree.Base.y + tree.Height * Random.Range(0.4f, 0.75f);
        Leaf leaf = CreateLeaf(position);

        if (midAir)
        {
            float floor = GroundAt(position) + 1f;
            leaf.Position.y = Mathf.Lerp(floor, Mathf.Max(crown, floor), Random.value);
            leaf.Age = LeafFadeIn;
        }
        else
        {
            leaf.Position.y = crown;
            // Cada una se suelta a su tiempo
            leaf.Age = -Random.Range(0f, 4f);
        }

        return leaf;
    }

    private Leaf DropLoose(Vector3 eye, bool first)
    {
        Vector3 position = eye + new Vector3(Random.Range(-leafDistance, leafDistance), 0f,
                                             Random.Range(-leafDistance, leafDistance));
        position.y = GroundAt(position) + Random.Range(first ? 1f : 9f, 22f);

        Leaf leaf = CreateLeaf(position);
        leaf.Age = first ? LeafFadeIn : -Random.Range(0f, 3f);
        return leaf;
    }

    private Leaf CreateLeaf(Vector3 position) => new Leaf
    {
        Position = position,
        Speed = Random.Range(fallSpeed.x, fallSpeed.y),
        Size = Random.Range(leafSize.x, leafSize.y),
        Phase = Random.value * 100f,
        Turn = Random.value * 360f,
        Color = leafColors[Random.Range(0, leafColors.Length)],
        Alive = true
    };

    private void Fall(ref Leaf leaf, float delta, Vector2 wind)
    {
        leaf.Age += delta;
        if (leaf.Age < 0f) return;

        if (leaf.Rest > 0f)
        {
            leaf.Rest -= delta;
            if (leaf.Rest <= 0f) leaf.Alive = false;
            return;
        }

        // Planea: al llegar a cada punta del vaivén cae más despacio, y cada una se mece distinto
        float swing = Swing(leaf);
        float glide = 0.55f + 0.45f * Mathf.Abs(Mathf.Cos(swing));
        float reach = sway * (0.4f + leaf.Phase * 0.37f % 1f);
        leaf.Position.x += (wind.x + Mathf.Cos(swing) * reach) * delta;
        leaf.Position.z += (wind.y + Mathf.Sin(swing * 0.73f) * reach) * delta;
        leaf.Position.y -= leaf.Speed * glide * delta;
        leaf.Turn += (25f + Mathf.Sin(swing) * 70f) * delta;

        float floor = GroundAt(leaf.Position) + leaf.Size * 0.25f;
        if (leaf.Position.y > floor) return;

        leaf.Position.y = floor;
        leaf.Rest = Random.Range(2f, 5f);
    }

    // Las sueltas que quedan atrás reaparecen del otro lado, así siempre hay parejo
    private void KeepAround(ref Leaf leaf, Vector3 eye)
    {
        float x = leaf.Position.x - eye.x;
        float z = leaf.Position.z - eye.z;
        if (Mathf.Abs(x) <= leafDistance && Mathf.Abs(z) <= leafDistance) return;

        float above = leaf.Position.y - GroundAt(leaf.Position);
        leaf.Position.x = eye.x + Mathf.Repeat(x + leafDistance, leafDistance * 2f) - leafDistance;
        leaf.Position.z = eye.z + Mathf.Repeat(z + leafDistance, leafDistance * 2f) - leafDistance;
        leaf.Position.y = GroundAt(leaf.Position) + above;
    }

    private void Draw(in Leaf leaf, Vector3 eye, float light, ref int count)
    {
        if (!leaf.Alive || leaf.Age <= 0f || IsSheltered(leaf.Position)) return;

        float edge = Mathf.Clamp01((1f - Flat(leaf.Position, eye) / leafDistance) * 4f);
        if (edge <= 0f) return;

        // En el aire muestra una cara y otra; en el suelo queda acostada
        bool resting = leaf.Rest > 0f;
        float face = resting ? 0.9f : Mathf.Abs(Mathf.Cos(Swing(leaf) * 1.7f));
        float width = leaf.Size * Mathf.Lerp(0.2f, 1f, face);
        float height = resting ? leaf.Size * 0.5f : leaf.Size;

        Color color = leaf.Color * (light * Mathf.Lerp(0.82f, 1.08f, face));
        float appear = Mathf.Clamp01(leaf.Age / LeafFadeIn);
        float leave = resting ? Mathf.Clamp01(leaf.Rest / LeafFadeOut) : 1f;
        float close = Mathf.Clamp01(((leaf.Position - eye).magnitude - 5f) / 9f);
        color.a = appear * leave * close * edge;

        Set(ref leafParticles[count++], leaf.Position, new Vector3(width, height, width), leaf.Turn, color);
    }

    private bool IsSheltered(Vector3 position)
    {
        if (shelter == null) return false;

        Bounds roof = shelter.bounds;
        return Flat(position, roof.center) < Mathf.Max(roof.extents.x, roof.extents.z);
    }

    private static float Swing(in Leaf leaf) => Time.time * (0.9f + leaf.Phase % 1f) + leaf.Phase;

    private static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

    // Solo los árboles con copa: los tocones y los arbustos no cuentan
    private static bool TryMeasure(Transform plant, out Tree tree)
    {
        tree = default;
        Bounds bounds = default;
        bool found = false;

        foreach (Renderer part in plant.GetComponentsInChildren<Renderer>())
        {
            if (!part.enabled || part is ParticleSystemRenderer) continue;

            if (found) bounds.Encapsulate(part.bounds);
            else bounds = part.bounds;
            found = true;
        }

        float height = bounds.max.y - plant.position.y;
        if (!found || height < TreeHeight) return false;

        tree = new Tree
        {
            Base = plant.position,
            Radius = Mathf.Max(bounds.extents.x, bounds.extents.z),
            Height = height
        };
        return true;
    }

    private static Vector3 Around(Vector3 center, float angle, float radius) =>
        center + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);

    private float GroundAt(Vector3 point) =>
        terrain != null ? terrain.SampleHeight(point) + terrain.transform.position.y : transform.position.y;

    // Un sistema sin emisión: las partículas se ubican a mano en cada cuadro
    private ParticleSystem CreateSystem(string label, Material material, int capacity, ParticleSystemSortMode sorting)
    {
        var holder = new GameObject(label);
        holder.transform.SetParent(transform, false);
        var system = holder.AddComponent<ParticleSystem>();
        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = system.main;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = Mathf.Max(1, capacity);
        main.startSize3D = true;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;

        ParticleSystem.EmissionModule emission = system.emission;
        emission.enabled = false;
        ParticleSystem.ShapeModule shape = system.shape;
        shape.enabled = false;

        var renderer = holder.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.sortMode = sorting;
        renderer.maxParticleSize = 0.08f;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        system.Play();
        return system;
    }

    private static void Set(ref ParticleSystem.Particle particle, Vector3 position, Vector3 size, float turn, Color color)
    {
        particle.position = position;
        particle.startSize3D = size;
        particle.rotation = turn;
        particle.startColor = color;
        particle.startLifetime = 1000f;
        particle.remainingLifetime = 500f;
    }

    // Ruido suave entre -1 y 1
    private static float Noise(float x, float y) => Mathf.Clamp((Mathf.PerlinNoise(x, y) - 0.5f) * 2.4f, -1f, 1f);
}
