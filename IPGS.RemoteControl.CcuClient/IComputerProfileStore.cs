namespace IPGS.RemoteControl.CcuClient;

/// <summary>
/// Interface quản lý lưu trữ danh sách máy tính ZCU và lịch sử kết nối.
/// </summary>
public interface IComputerProfileStore
{
    /// <summary>Lấy danh sách tất cả máy tính đã lưu.</summary>
    IReadOnlyList<ComputerProfile> GetAll();

    /// <summary>Lấy thông tin máy tính theo ID.</summary>
    ComputerProfile? GetById(string id);

    /// <summary>Thêm mới hoặc cập nhật thông tin máy tính.</summary>
    ComputerProfile Save(ComputerProfile profile);

    /// <summary>Xóa máy tính khỏi danh sách theo ID.</summary>
    bool Delete(string id);

    /// <summary>Xóa nhiều máy (xóa hàng loạt), ghi file một lần. Trả về số máy đã xóa.</summary>
    int DeleteMany(IEnumerable<string> ids);

    /// <summary>Sau khi gỡ Remote Agent: xóa token + vân tay TLS, giữ IP/SSH để cài lại.</summary>
    bool MarkAgentRemoved(string id);

    /// <summary>
    /// Ghi nhận lịch sử kết nối tới host:port. 
    /// Nếu đã có trong danh sách thì cập nhật LastConnectedAt, nếu chưa có thì tạo mới profile.
    /// </summary>
    ComputerProfile RecordConnection(string host, int port, string token, string? name = null);
}
