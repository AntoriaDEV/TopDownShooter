using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;


[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    public enum WeaponType
    {
        Standard,
        Sniper,
        Shotgun,
        MachineGun
    }

    [Header("References")]
    public Camera playerCamera;
    public Transform characterVisual;
    public Transform firePoint;
    public BulletProjectile bulletPrefab;

    [Header("Input Actions")]
    public InputActionReference moveAction;
    public InputActionReference aimAction;
    public InputActionReference fireAction;

    [Header("Movement")]
    public float moveSpeed = 7f;
    public float gravity = -25f;

    [Header("Attack Stats")]
    public float attacksPerSecond = 5f;
    public float attackDamage = 10f;

    [Header("Bullets")]
    public float bulletSpeed = 30f;
    public float bulletLifetime = 3f;

    [Header("Bullet Mask (Include enemies and walls, exclude player)")]
    public LayerMask bulletHitLayers = ~0;

    [Header("Weapon")]
    public WeaponType weapon = WeaponType.Standard;
    public int shotgunPellets = 7;
    public float shotgunSpread = 35f;
    public float machineGunSpread = 5f;

    [Header("Upgrade Menu")]
    public GameObject upgradePanel;

    [Header("Buttons: Attack Speed, Damage, Move Speed, Sniper, Shotgun, Machine Gun")]
    public Button[] upgradeButtons = new Button[6];

    private CharacterController controller;

    private Vector3 aimDirection = Vector3.forward;

    private float verticalVelocity;
    private float attackCooldown;
    private float timeScaleBeforeMenu = 1f;

    private int totalKills;
    private int pendingUpgrades;

    private bool upgradeMenuOpen;
    private bool enabledMove;
    private bool enabledAim;
    private bool enabledFire;

    public int TotalKills => totalKills;
    public float MoveSpeed => moveSpeed;
    public WeaponType CurrentWeapon => weapon;

    public float CurrentAttackSpeed => Mathf.Max(0.1f, attacksPerSecond * GetAttackSpeedMultiplier());
    public float CurrentAttackDamage => attackDamage * GetDamageMultiplier();

    private void Awake()
    {
        controller = GetComponent<CharacterController>();

        if (playerCamera == null)
        {
            playerCamera = Camera.main;
        }

        if (characterVisual == null)
        {
            characterVisual = transform;
        }

        if (playerCamera == null || firePoint == null || bulletPrefab == null ||
            moveAction == null || aimAction == null || fireAction == null ||
            upgradePanel == null || upgradeButtons == null || upgradeButtons.Length != 6)
        {
            Debug.LogError("Assign all player references, Input Actions, the upgrade panel, and six upgrade buttons.", this);
            enabled = false;
            return;
        }

        for (int i = 0; i < upgradeButtons.Length; i++)
        {
            if (upgradeButtons[i] == null)
            {
                Debug.LogError("An upgrade button is missing.", this);
                enabled = false;
                return;
            }
        }

        for (int i = 0; i < upgradeButtons.Length; i++)
        {
            int upgradeIndex = i;
            upgradeButtons[i].onClick.AddListener(() => ChooseUpgrade(upgradeIndex));
        }

        upgradePanel.SetActive(false);
        RefreshUpgradeButtons();
    }

    private void OnEnable()
    {
        enabledMove = EnableAction(moveAction);
        enabledAim = EnableAction(aimAction);
        enabledFire = EnableAction(fireAction);

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void OnDisable()
    {
        DisableAction(moveAction, enabledMove);
        DisableAction(aimAction, enabledAim);
        DisableAction(fireAction, enabledFire);

        if (upgradeMenuOpen)
        {
            Time.timeScale = timeScaleBeforeMenu;
            upgradeMenuOpen = false;

            if (upgradePanel != null)
            {
                upgradePanel.SetActive(false);
            }
        }
    }

    private void Update()
    {
        if (Time.timeScale <= 0f || upgradeMenuOpen)
        {
            return;
        }

        HandleMovement();
        HandleAim();
        HandleAttack();
    }

    private bool EnableAction(InputActionReference inputAction)
    {
        if (inputAction == null || inputAction.action.enabled)
        {
            return false;
        }

        inputAction.action.Enable();
        return true;
    }

    private void DisableAction(InputActionReference inputAction, bool enabledHere)
    {
        // Leave actions enabled if another component enabled them first.
        if (inputAction != null && enabledHere)
        {
            inputAction.action.Disable();
        }
    }

    private void HandleMovement()
    {
        Vector2 input = moveAction.action.ReadValue<Vector2>();

        // Prevent faster diagonal movement.
        input = Vector2.ClampMagnitude(input, 1f);

        // World-space movement keeps W pointing toward the top of the map.
        Vector3 moveDirection = new Vector3(input.x, 0f, input.y);

        if (controller.isGrounded && verticalVelocity < 0f)
        {
            verticalVelocity = -2f;
        }

        verticalVelocity += gravity * Time.deltaTime;

        Vector3 velocity = moveDirection * moveSpeed;
        velocity.y = verticalVelocity;

        CollisionFlags collisions = controller.Move(velocity * Time.deltaTime);

        // Stop rising when hitting a ceiling.
        if ((collisions & CollisionFlags.Above) != 0 && verticalVelocity > 0f)
        {
            verticalVelocity = 0f;
        }

        if ((collisions & CollisionFlags.Below) != 0 && verticalVelocity < 0f)
        {
            verticalVelocity = -2f;
        }
    }

    private void HandleAim()
    {
        Vector2 mousePosition = aimAction.action.ReadValue<Vector2>();

        Ray ray = playerCamera.ScreenPointToRay(mousePosition);
        Plane aimPlane = new Plane(Vector3.up, firePoint.position);

        if (!aimPlane.Raycast(ray, out float distance))
        {
            return;
        }

        Vector3 targetPosition = ray.GetPoint(distance);
        Vector3 direction = targetPosition - characterVisual.position;
        direction.y = 0f;

        if (direction.sqrMagnitude < 0.001f)
        {
            return;
        }

        aimDirection = direction.normalized;

        // Rotate the upright pivot around world Y.
        float angle = Mathf.Atan2(aimDirection.x, aimDirection.z) * Mathf.Rad2Deg;
        characterVisual.rotation = Quaternion.Euler(0f, angle, 0f);
    }

    private void HandleAttack()
    {
        attackCooldown = Mathf.Max(0f, attackCooldown - Time.deltaTime);

        if (fireAction.action.IsPressed() && attackCooldown <= 0f)
        {
            FireWeapon();
            attackCooldown = 1f / CurrentAttackSpeed;
        }
    }

    private void FireWeapon()
    {
        switch (weapon)
        {
            case WeaponType.Shotgun:
                {
                    int pelletCount = Mathf.Max(1, shotgunPellets);

                    for (int i = 0; i < pelletCount; i++)
                    {
                        float angle = 0f;

                        if (pelletCount > 1)
                        {
                            float spreadPosition = i / (float)(pelletCount - 1);
                            angle = Mathf.Lerp(-shotgunSpread * 0.5f, shotgunSpread * 0.5f, spreadPosition);
                        }

                        SpawnBullet(angle);
                    }

                    break;
                }

            case WeaponType.MachineGun:
                {
                    float angle = Random.Range(-machineGunSpread * 0.5f, machineGunSpread * 0.5f);
                    SpawnBullet(angle);
                    break;
                }

            default:
                {
                    SpawnBullet(0f);
                    break;
                }
        }
    }

    private void SpawnBullet(float angle)
    {
        Vector3 direction = Quaternion.AngleAxis(angle, Vector3.up) * aimDirection;

        BulletProjectile bullet = Instantiate(bulletPrefab, firePoint.position, Quaternion.LookRotation(direction));
        bullet.Initialize(this, direction, CurrentAttackDamage, bulletSpeed, bulletLifetime, bulletHitLayers);
    }

    private float GetAttackSpeedMultiplier()
    {
        switch (weapon)
        {
            case WeaponType.Sniper:
                return 0.35f;

            case WeaponType.Shotgun:
                return 0.55f;

            case WeaponType.MachineGun:
                return 2.5f;

            default:
                return 1f;
        }
    }

    private float GetDamageMultiplier()
    {
        switch (weapon)
        {
            case WeaponType.Sniper:
                return 4.5f;

            case WeaponType.Shotgun:
                return 0.45f;

            case WeaponType.MachineGun:
                return 0.5f;

            default:
                return 1f;
        }
    }

    public void RegisterKill()
    {
        totalKills++;

        if (totalKills % 10 != 0)
        {
            return;
        }

        pendingUpgrades++;

        if (!upgradeMenuOpen)
        {
            OpenUpgradeMenu();
        }
    }

    private void OpenUpgradeMenu()
    {
        timeScaleBeforeMenu = Time.timeScale;
        upgradeMenuOpen = true;

        RefreshUpgradeButtons();
        upgradePanel.SetActive(true);

        Time.timeScale = 0f;
    }

    private void ChooseUpgrade(int index)
    {
        if (!upgradeMenuOpen || pendingUpgrades <= 0)
        {
            return;
        }

        switch (index)
        {
            case 0:
                attacksPerSecond *= 1.2f;
                break;

            case 1:
                attackDamage *= 1.25f;
                break;

            case 2:
                moveSpeed *= 1.15f;
                break;

            case 3:
                if (weapon == WeaponType.Sniper)
                {
                    return;
                }

                weapon = WeaponType.Sniper;
                break;

            case 4:
                if (weapon == WeaponType.Shotgun)
                {
                    return;
                }

                weapon = WeaponType.Shotgun;
                break;

            case 5:
                if (weapon == WeaponType.MachineGun)
                {
                    return;
                }

                weapon = WeaponType.MachineGun;
                break;

            default:
                return;
        }

        pendingUpgrades--;

        if (pendingUpgrades > 0)
        {
            RefreshUpgradeButtons();
            return;
        }

        upgradeMenuOpen = false;
        upgradePanel.SetActive(false);

        Time.timeScale = timeScaleBeforeMenu;

        // Prevent the upgrade selection click from immediately firing.
        attackCooldown = 1f / CurrentAttackSpeed;
    }

    private void RefreshUpgradeButtons()
    {
        string[] labels =
        {
            "Attack Speed\n+20% base attack speed",
            "Attack Damage\n+25% base damage",
            "Move Speed\n+15% movement speed",
            "Sniper\n0.35x fire rate | 4.5x damage",
            $"Shotgun\n{Mathf.Max(1, shotgunPellets)} pellets | 0.55x fire rate\n0.45x damage per pellet",
            "Machine Gun\n2.5x fire rate | 0.5x damage"
        };

        for (int i = 0; i < upgradeButtons.Length; i++)
        {
            TMP_Text label = upgradeButtons[i].GetComponentInChildren<TMP_Text>(true);

            if (label != null)
            {
                label.text = labels[i];
            }

            upgradeButtons[i].interactable = true;
        }

        // Weapon upgrades replace the current weapon type.
        upgradeButtons[3].interactable = weapon != WeaponType.Sniper;
        upgradeButtons[4].interactable = weapon != WeaponType.Shotgun;
        upgradeButtons[5].interactable = weapon != WeaponType.MachineGun;
    }

}