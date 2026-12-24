using System.ComponentModel.DataAnnotations;
using NUnit.Framework;
using QuanLySanBong.Models;
using QuanLySanBong.Services;
using QuanLySanBong.ViewModels;

namespace QuanLySanBong.Tests;

[TestFixture]
public class DomainAndValidationTests
{
    private static List<ValidationResult> ValidateModel(object model)
    {
        var results = new List<ValidationResult>();
        var ctx = new ValidationContext(model);
        Validator.TryValidateObject(model, ctx, results, validateAllProperties: true);
        return results;
    }

    [Test]
    public void RegisterViewModel_ValidData_PassesValidation()
    {
        var model = new RegisterViewModel
        {
            HoTen = "Nguyễn Văn An",
            TenDangNhap = "nguyenvanan",
            Email = "an.nguyen@example.com",
            SoDienThoai = "0909123456",
            MatKhau = "SanPhui@90",
            NhapLaiMatKhau = "SanPhui@90"
        };

        var errors = ValidateModel(model);
        Assert.That(errors, Is.Empty);
    }

    [Test]
    public void RegisterViewModel_UsernameWithSpace_FailsValidation()
    {
        var model = new RegisterViewModel
        {
            HoTen = "Nguyễn Văn An",
            TenDangNhap = "binz ",
            Email = "an.nguyen@example.com",
            SoDienThoai = "0909123456",
            MatKhau = "SanPhui@90",
            NhapLaiMatKhau = "SanPhui@90"
        };

        var errors = ValidateModel(model);
        Assert.That(errors.Any(e => e.MemberNames.Contains(nameof(RegisterViewModel.TenDangNhap))), Is.True);
    }

    [Test]
    public void RegisterViewModel_InvalidPhone_FailsValidation()
    {
        var model = new RegisterViewModel
        {
            HoTen = "Nguyễn Văn An",
            TenDangNhap = "nguyenvanan",
            Email = "an.nguyen@example.com",
            SoDienThoai = "12345",
            MatKhau = "SanPhui@90",
            NhapLaiMatKhau = "SanPhui@90"
        };

        var errors = ValidateModel(model);
        Assert.That(errors.Any(e => e.MemberNames.Contains(nameof(RegisterViewModel.SoDienThoai))), Is.True);
    }

    [Test]
    public void TinhThanhVietNam_HasAll34CurrentProvinces()
    {
        Assert.That(TinhThanhVietNam.DanhSach.Count, Is.EqualTo(34));
        Assert.That(TinhThanhVietNam.DanhSach, Does.Contain("Hồ Chí Minh"));
        Assert.That(TinhThanhVietNam.DanhSach, Does.Contain("Hà Nội"));
        Assert.That(TinhThanhVietNam.DanhSach, Does.Contain("Đà Nẵng"));
    }

    [Test]
    public void KeoDau_DefaultStatusIsDangTimDoi()
    {
        var keo = new KeoDau
        {
            TenDoiChu = "FC Nhóm 7",
            SoDienThoaiLienHe = "0909123456"
        };

        Assert.That(keo.TrangThai, Is.EqualTo("Đang tìm đối"));
        Assert.That(keo.TrinhDo, Is.EqualTo("Trung bình"));
        Assert.That(keo.TiLeChiaTien, Is.EqualTo("Chia đôi 50-50"));
    }

    [Test]
    public void CourtDataRules_RejectsInvalidCapacity()
    {
        var invalidType = new LoaiSan { TenLoaiSan = "Sân 9 người", SoLuongToiDa = 9 };
        var error = CourtDataRules.ValidateType(invalidType);
        Assert.That(error, Is.Not.Null.And.Not.Empty);

        var validType = new LoaiSan { TenLoaiSan = "Sân 7 người", SoLuongToiDa = 7 };
        Assert.That(CourtDataRules.ValidateType(validType), Is.Null);
    }
}
