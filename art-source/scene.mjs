const width = 640;
const height = 300;
const plates = [
  new URL('./plates/radio.png', import.meta.url).href,
  new URL('./plates/archive.png', import.meta.url).href,
  new URL('./plates/shutdown.png', import.meta.url).href,
  new URL('./plates/finale.png', import.meta.url).href,
];

// Crops are in source pixels. The operator view pushes in on the same receiver.
const frames = [
  { plate: 0, crop: [0, 62, 1344, 630], carrier: 0, night: 0 },
  { plate: 0, crop: [0, 62, 1344, 630], carrier: 0.62, night: 0 },
  { plate: 0, crop: [0, 62, 1344, 630], carrier: 0.95, night: 0.24 },
  { plate: 0, crop: [320, 160, 1024, 480], carrier: 0.35, night: 0.08 },
  { plate: 1, crop: [0, 90, 1344, 630], carrier: 0, night: 0 },
  { plate: 2, crop: [0, 62, 1344, 630], carrier: 0, night: 0 },
  { plate: 3, crop: [0, 62, 1344, 630], carrier: 0, night: 0 },
];

export async function renderScenes(THREE, canvas, collect) {
  const loader = new THREE.TextureLoader();
  const textures = await Promise.all(plates.map(source => loader.loadAsync(source)));
  for (const texture of textures) {
    texture.colorSpace = THREE.SRGBColorSpace;
    texture.minFilter = THREE.NearestFilter;
    texture.magFilter = THREE.NearestFilter;
    texture.generateMipmaps = false;
  }

  const renderer = new THREE.WebGLRenderer({ canvas, antialias: false, preserveDrawingBuffer: true });
  renderer.setPixelRatio(1);
  renderer.setSize(width, height, false);
  const camera = new THREE.OrthographicCamera(-1, 1, 1, -1, 0.1, 5);
  camera.position.z = 1;
  const scene = new THREE.Scene();
  const geometry = new THREE.PlaneGeometry(2, 2);
  const material = new THREE.ShaderMaterial({
    uniforms: {
      imageMap: { value: textures[0] },
      crop: { value: new THREE.Vector4() },
      carrier: { value: 0 },
      night: { value: 0 },
    },
    vertexShader: /* glsl */ `
      varying vec2 positionOnPlate;
      void main() {
        positionOnPlate = vec2(uv.x, 1.0 - uv.y);
        gl_Position = projectionMatrix * modelViewMatrix * vec4(position, 1.0);
      }
    `,
    fragmentShader: /* glsl */ `
      uniform sampler2D imageMap;
      uniform vec4 crop;
      uniform float carrier;
      uniform float night;
      varying vec2 positionOnPlate;

      void main() {
        vec2 platePixel = crop.xy + positionOnPlate * crop.zw;
        vec2 samplePoint = platePixel / vec2(1344.0, 768.0);
        vec3 original = texture2D(imageMap, vec2(samplePoint.x, 1.0 - samplePoint.y)).rgb;

        // Keep the light attached to the analog scale and let it spill onto the instrument.
        vec2 dial = platePixel - vec2(947.0, 344.0);
        float face = 1.0 - smoothstep(0.60, 1.0, length(dial / vec2(186.0, 42.0)));
        float spill = exp(-dot(dial / vec2(225.0, 82.0), dial / vec2(225.0, 82.0)) * 1.9);
        float litFace = smoothstep(0.20, 0.68, original.r) * face;
        vec2 signal = platePixel - vec2(796.0, 391.0);
        float pilot = 1.0 - smoothstep(4.0, 7.0, length(signal));
        float pilotGlow = exp(-dot(signal, signal) / 250.0);
        vec3 dusk = mix(original, original * vec3(0.55, 0.76, 1.07), night * (1.0 - spill));
        vec3 lit = dusk + carrier * (0.24 * litFace + 0.024 * spill + 0.085 * pilotGlow)
          * vec3(1.0, 0.54, 0.19);
        lit = mix(lit, vec3(0.96, 0.31, 0.055), carrier * pilot);
        gl_FragColor = vec4(lit, 1.0);
        #include <colorspace_fragment>
      }
    `,
  });
  scene.add(new THREE.Mesh(geometry, material));

  try {
    for (const frame of frames) {
      material.uniforms.imageMap.value = textures[frame.plate];
      material.uniforms.crop.value.set(...frame.crop);
      material.uniforms.carrier.value = frame.carrier;
      material.uniforms.night.value = frame.night;
      renderer.render(scene, camera);
      collect(canvas.toDataURL('image/png'));
    }
  } finally {
    geometry.dispose();
    material.dispose();
    for (const texture of textures) texture.dispose();
    renderer.dispose();
  }
}

