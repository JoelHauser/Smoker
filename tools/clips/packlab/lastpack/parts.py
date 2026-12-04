def crushed_part(pp, c):
    """The pack's outer walls (the lid shut: one closed surface), cut fine, crushed by c, at pose pp (root frame): [(verts, tris)]."""
    out = []
    for n_ in ('pack_body',):       # (the lid stays open, clear of the fist)
        v, t_ = OBJ[n_]
        v = v + K.HINGE if n_ == 'pack_lid' else v         # (the lid's mesh is about its hinge: without this it lay across the index, 2026-12-03)
        t_ = t_[t_[:, 3] == 0][:, :3]
        tri = v[t_]
        for _ in range(4):
            m = (tri + np.roll(tri, -1, axis=1)) / 2
            tri = np.concatenate([np.stack([tri[:, 0], m[:, 0], m[:, 2]], 1), np.stack([m[:, 0], tri[:, 1], m[:, 1]], 1),
                                  np.stack([m[:, 2], m[:, 1], tri[:, 2]], 1), m])
        out.append(tri.reshape(-1, 3))
    P = packcrush.crushed(np.concatenate(out), c, (K.X0, K.X1, K.Y0, K.Y1, K.Z0, K.Z1), K.CRUSH_SEED) @ preview.q2m(pp[1]).T + pp[0]
    return [(P, np.arange(len(P)).reshape(-1, 3))]
