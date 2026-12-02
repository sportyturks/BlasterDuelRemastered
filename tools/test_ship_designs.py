import unittest

import numpy as np
from PIL import Image

from ship_atlas import ATLAS_SIZE, FRAME_SIZE, SOURCE_SIZE, build
from ship_designs import DESIGNS, render


class ShipDesignTests(unittest.TestCase):
    def test_atlas_order_padding_and_compact_silhouettes(self):
        neutral_masks = []
        for design in DESIGNS:
            with self.subTest(design=design):
                sources = [render(design, frame, SOURCE_SIZE) for frame in range(17)]
                atlas, light, dark = build(sources)
                self.assertEqual((atlas.size, atlas.mode), (ATLAS_SIZE, "RGBA"))
                self.assertEqual(light.size, dark.size)
                frames = set()
                for index in range(20):
                    x, y = index % 5 * 248, index // 5 * 188
                    slot = np.asarray(atlas.crop((x, y, x + 248, y + 188)))
                    if index >= 17:
                        self.assertFalse(slot.any())
                        continue
                    frame = slot[4:184, 4:244]
                    expected = sources[index].convert("RGBa").resize(
                        FRAME_SIZE, Image.Resampling.LANCZOS).convert("RGBA")
                    np.testing.assert_array_equal(frame[:, :, 3], np.asarray(expected)[:, :, 3])
                    np.testing.assert_array_equal(slot, np.pad(frame, ((4, 4), (4, 4), (0, 0)), mode="edge"))
                    frames.add(frame.tobytes())
                    compact = Image.fromarray(frame[:, :, 3]).resize((36, 27), Image.Resampling.LANCZOS)
                    mask = np.asarray(compact) >= 128
                    self.assertGreaterEqual(mask.sum(), 100)
                    self.assertFalse(mask[[0, -1], :].any() or mask[:, [0, -1]].any())
                    if index == 8:
                        neutral_masks.append(mask)
                self.assertEqual(len(frames), 17)
        for index, mask in enumerate(neutral_masks):
            for other in neutral_masks[:index]:
                self.assertGreater(np.count_nonzero(mask ^ other), 50)


if __name__ == "__main__":
    unittest.main()
