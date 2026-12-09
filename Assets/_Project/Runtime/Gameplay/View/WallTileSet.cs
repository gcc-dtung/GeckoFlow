using UnityEngine;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Bộ dữ liệu mesh tường và bảng tra cứu 256 mask hàng xóm → (mesh, số góc xoay 90° CW)
    /// được bake sẵn bởi công cụ Editor <c>WallTileSetBaker</c>.
    /// </summary>
    public sealed class WallTileSet : ScriptableObject
    {
        /// <summary>Giá trị chỉ mục đánh dấu không tìm thấy mesh phù hợp cho mask.</summary>
        public const byte MissingMeshIndex = 255;

        /// <summary>Kích thước bảng tra cứu cho toàn bộ mask 8 bit (0..255).</summary>
        public const int MaskTableSize = 256;

        private static readonly Quaternion[] QuarterRotations =
        {
            Quaternion.identity,
            Quaternion.Euler(0f, 90f, 0f),
            Quaternion.Euler(0f, 180f, 0f),
            Quaternion.Euler(0f, 270f, 0f),
        };

        [SerializeField] private Mesh[] meshes;
        [SerializeField] private byte[] meshIndexByMask;
        [SerializeField] private byte[] quarterTurnsByMask;

        /// <summary>Số lượng mesh gạch tường đã bake trong bộ.</summary>
        public int MeshCount => meshes != null ? meshes.Length : 0;

        /// <summary>
        /// Tra cứu mesh và góc xoay tương ứng với mask 8 bit hàng xóm <paramref name="mask"/>.
        /// Mask được chuẩn hóa bằng <see cref="WallTileMath.Canonicalize"/> trước khi tra bảng.
        /// Trả về <c>false</c> nếu bảng chưa có dữ liệu hoặc mục tra bằng 255.
        /// </summary>
        public bool TryGet(int mask, out Mesh mesh, out Quaternion rotation)
        {
            mesh = null;
            rotation = Quaternion.identity;

            if (meshes == null
                || meshIndexByMask == null
                || quarterTurnsByMask == null
                || meshIndexByMask.Length < MaskTableSize
                || quarterTurnsByMask.Length < MaskTableSize)
            {
                return false;
            }

            int canonical = WallTileMath.Canonicalize(mask);
            byte meshIndex = meshIndexByMask[canonical];
            if (meshIndex == MissingMeshIndex || meshIndex >= meshes.Length)
            {
                return false;
            }

            Mesh candidate = meshes[meshIndex];
            if (candidate == null)
            {
                return false;
            }

            int quarterTurns = quarterTurnsByMask[canonical] & 3;
            mesh = candidate;
            rotation = QuarterRotations[quarterTurns];
            return true;
        }

        /// <summary>
        /// Gán dữ liệu đã bake (danh sách mesh và hai bảng tra cứu 256 phần tử).
        /// Dùng cho công cụ bake trong Editor và test.
        /// </summary>
        public void SetBakedData(Mesh[] newMeshes, byte[] newMeshIndexByMask, byte[] newQuarterTurnsByMask)
        {
            meshes = newMeshes;
            meshIndexByMask = newMeshIndexByMask;
            quarterTurnsByMask = newQuarterTurnsByMask;
        }
    }
}
