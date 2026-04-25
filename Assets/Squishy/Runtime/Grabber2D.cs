using UnityEngine;

namespace Squishy
{
    /// <summary>
    /// Pointer (mouse / touch) interaction bridge — screen-space click → world-space
    /// grab on a SoftBody2D. Equivalent to the web version's Grabber2D.
    /// Drives body.StartGrab / MoveGrabbed / EndGrab based on Input state.
    /// </summary>
    public class Grabber2D
    {
        readonly SoftBody2D body;
        readonly Camera cam;
        readonly SquishyController owner;
        readonly Transform worldRoot;

        public float GrabRadius;
        public float MaxDrag;

        bool dragging;

        public Grabber2D(SquishyController owner, SoftBody2D body, Camera cam,
            Transform worldRoot, float worldW, float worldH)
        {
            this.owner     = owner;
            this.body      = body;
            this.cam       = cam;
            this.worldRoot = worldRoot;
            float minDim   = Mathf.Min(worldW, worldH);
            GrabRadius     = minDim * 0.15f;
            MaxDrag        = minDim * 0.40f;
        }

        /// <summary>Call once per frame (Update) from the controller.</summary>
        public void Tick()
        {
            if (Input.GetMouseButtonDown(0))
            {
                if (TryScreenToWorld(Input.mousePosition, out var wp))
                {
                    float perGrabMaxDrag = ResolvePerGrabMaxDrag(wp.x, wp.y);
                    if (body.StartGrab(wp.x, wp.y, GrabRadius, perGrabMaxDrag))
                        dragging = true;
                }
            }
            else if (Input.GetMouseButton(0) && dragging)
            {
                if (TryScreenToWorld(Input.mousePosition, out var wp))
                    body.MoveGrabbed(wp.x, wp.y);
            }
            else if (Input.GetMouseButtonUp(0) ||
                     !Input.GetMouseButton(0) && dragging)
            {
                if (dragging)
                {
                    body.EndGrab();
                    dragging = false;
                }
            }

            // Safety: if we lose focus or the app is suspended mid-drag, release.
            if (dragging && !Application.isFocused)
            {
                body.EndGrab();
                dragging = false;
            }
        }

        /// <summary>Release any active grab — used on mode switch / reset.</summary>
        public void ForceRelease()
        {
            if (dragging || body.GrabActive)
            {
                body.EndGrab();
                dragging = false;
            }
        }

        float ResolvePerGrabMaxDrag(float wx, float wy)
        {
            var regions = owner.GetRegions();
            if (regions == null || regions.Count == 0) return MaxDrag;

            // World space → UV. WorldRoot is centered on origin, axes aligned.
            Vector3 local = worldRoot.InverseTransformPoint(new Vector3(wx, wy, 0f));
            float u = local.x / owner.WorldWidth + 0.5f;
            float v = 0.5f - local.y / owner.WorldHeight;
            int idx = RegionQuery.FindRegionAt(u, v, regions);
            if (idx < 0) return MaxDrag;

            float minDim = Mathf.Min(owner.WorldWidth, owner.WorldHeight);
            return minDim * (regions[idx].maxDragPct / 100f);
        }

        bool TryScreenToWorld(Vector3 screenPos, out Vector3 world)
        {
            if (cam == null) { world = default; return false; }
            float depth = Mathf.Abs(cam.transform.position.z - worldRoot.position.z);
            Vector3 sp = new Vector3(screenPos.x, screenPos.y, depth);
            Vector3 w = cam.ScreenToWorldPoint(sp);
            // Project back into the worldRoot's local xy plane (z=0 in its space).
            Vector3 local = worldRoot.InverseTransformPoint(w);
            local.z = 0f;
            world = worldRoot.TransformPoint(local);
            return true;
        }
    }
}
